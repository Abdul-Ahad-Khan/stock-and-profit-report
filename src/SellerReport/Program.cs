using Microsoft.Data.SqlClient;
using SellerReport;
using SellerReport.Output;
using SellerReport.Rules;
using SellerReport.Sample;

var command = args.FirstOrDefault() ?? "run";

try
{
    var project = ProjectFolder();
    var settings = Settings.Load(project);
    var input = Path.Combine(project, settings.InputFolder);
    var database = new Database(settings, Path.Combine(project, "sql"));

    switch (command)
    {
        case "run":
            Run(project, settings, input, database);
            return 0;
        case "sample":
            SampleData.Write(input, settings);
            Console.WriteLine($"Wrote the four sample files to {settings.InputFolder}.");
            return 0;
        case "check":
            return DatabaseChecks.Run(input, settings, database) ? 0 : 1;
        default:
            Console.WriteLine(
                """
                dotnet run --project src/SellerReport             load the files and make the Excel file
                dotnet run --project src/SellerReport -- check    load twice, then compare SQL with the files
                dotnet run --project src/SellerReport -- sample   write the made-up input files again
                """);
            return command is "help" or "--help" ? 0 : 1;
    }
}
catch (SqlException problem)
{
    Console.Error.WriteLine($"SQL Server said: {problem.Message}");
    Console.Error.WriteLine("Is SQL Server running, and is connectionString in settings.json right for this computer?");
    return 1;
}
catch (Exception problem) when (problem is InvalidDataException or InvalidOperationException or IOException
    or PlatformNotSupportedException)
{
    Console.Error.WriteLine(problem.Message);
    return 1;
}

static void Run(string project, Settings settings, string input, Database database)
{
    Console.WriteLine("Preparing the database");
    database.Create();
    Console.WriteLine($"Loading {settings.InputFolder}");
    new Loader(database, settings).LoadAll(input);

    var report = ReportBuilder.Build(
        database.Products(), database.StockOnReportDate(), database.FeesOnReportDate(),
        database.UnitsLast28Days(), database.WeeklySales(), settings);

    ExcelReport.Write(Path.Combine(project, settings.OutputFile), report, settings);
    var orderNow = report.Actions.Count(a => a.Status == ActionStatus.OrderNow);
    Console.WriteLine($"Made {settings.OutputFile}: {report.Actions.Count} products, {orderNow} to order now.");
}

// Commands work from any folder inside the project.
static string ProjectFolder()
{
    for (var folder = new DirectoryInfo(Environment.CurrentDirectory); folder is not null; folder = folder.Parent)
        if (File.Exists(Path.Combine(folder.FullName, "settings.json")))
            return folder.FullName;
    throw new IOException("Can't find settings.json. Run this from the project folder.");
}
