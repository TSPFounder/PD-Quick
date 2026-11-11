using System.IO;
using DWM.Shared.Projects;
using Newtonsoft.Json.Linq;
using PDQStudio.Services;
using PDQStudio.Tools;
using SysML;

// UAV OOSEM baseline loader for PD Quick. See README.md beside this file.
internal static class Program
{
    private const string Usage = """
        UavOosemSeed projects
        UavOosemSeed seed   --baseline <uav_baseline.json> --project <project id> [--database <PDQuick.db>]
        UavOosemSeed export --baseline <uav_baseline.json> --project <project id> --out <folder> [--database <PDQuick.db>]
        UavOosemSeed umodel --baseline <uav_baseline.json> --ump <SystemModel.ump> [--dry-run]
        UavOosemSeed register --project <project id> --models <folder>[;<folder>...] [--database <PDQuick.db>]

        The database defaults to %APPDATA%\PD Quick\PDQuick.db. Close PD Quick before seed.
        """;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0) { Console.WriteLine(Usage); return 2; }
            var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--")) throw new ArgumentException("Unexpected argument: " + args[i]);
                if (args[i] == "--dry-run") flags.Add(args[i]);
                else if (i + 1 < args.Length) options[args[i]] = args[++i];
                else throw new ArgumentException(args[i] + " needs a value.");
            }
            string Need(string name) => options.TryGetValue(name, out var value) ? value : throw new ArgumentException(name + " is required.\n" + Usage);
            string Database() => options.TryGetValue("--database", out var value) ? value : SystemsLibraryStore.DefaultPath;
            switch (args[0].ToLowerInvariant())
            {
                case "projects": return Projects();
                case "seed": return Seed(Need("--baseline"), Database(), Need("--project"));
                case "export": return Export(Need("--baseline"), Database(), Need("--project"), Need("--out"));
                case "register": return Register(Database(), Need("--project"), Need("--models"));
                case "umodel": return UModel(Need("--baseline"), Need("--ump"), flags.Contains("--dry-run"));
                default: Console.WriteLine(Usage); return 2;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAILED: " + ex.Message);
            return 1;
        }
    }

    private static int Projects()
    {
        var library = new WorldLibraryStore().Load();
        if (library.Worlds.Count == 0) Console.WriteLine("No projects. Create one on the PD Quick Dashboard first.");
        foreach (var world in library.Worlds) Console.WriteLine($"{world.WorldId}\t{world.Name}");
        return 0;
    }

    private static int Seed(string baseline, string database, string project)
    {
        if (File.Exists(database))
        {
            var backup = database + ".before-uav-seed-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ");
            File.Copy(database, backup);
            Console.WriteLine("Backup: " + backup);
        }
        else Console.WriteLine("Note: " + database + " does not exist yet and will be created.");
        var result = UavOosemSeeder.Seed(baseline, database, project);
        foreach (var line in result.Created) Console.WriteLine("  + " + line);
        Console.WriteLine($"SEED_OK project={project} created={result.Created.Count} missions={result.MissionIds.Count} " +
            $"requirements={result.RequirementIds.Count} systems={result.SystemIds.Count} wbs={result.WbsId}");
        return 0;
    }

    private static int Export(string baseline, string database, string project, string output)
    {
        foreach (var file in UavOosemSeeder.Export(baseline, database, project, output)) Console.WriteLine("  " + file);
        Console.WriteLine("EXPORT_OK");
        return 0;
    }

    private static int Register(string database, string project, string folders)
    {
        var files = UavOosemSeeder.RegisterModels(database, project, folders.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        foreach (var file in files) Console.WriteLine("  " + file);
        Console.WriteLine("REGISTER_OK models=" + files.Count);
        return 0;
    }

    private static int UModel(string baseline, string ump, bool dryRun)
    {
        var plans = UavUModelDiagrams.Build(JObject.Parse(File.ReadAllText(baseline)));
        if (dryRun)
        {
            foreach (var plan in plans) Console.WriteLine($"  {plan.Kind}: {plan.Title} ({plan.Template.Nodes.Count} elements, {plan.Template.Links.Count} relationships)");
            Console.WriteLine("UMODEL_DRY_RUN diagrams=" + plans.Count);
            return 0;
        }
        using var creator = new SysmlDiagramCreator(visible: true, leaveOpen: true);
        if (!File.Exists(ump)) creator.CreateProject(ump);
        foreach (var plan in plans)
        {
            var title = creator.Create(ump, SysmlDiagramCreator.Kinds.Single(k => k.Label == plan.Kind), plan.Title, plan.Template);
            Console.WriteLine($"  + {plan.Kind}: {title}");
        }
        Console.WriteLine("UMODEL_OK diagrams=" + plans.Count + " project=" + Path.GetFullPath(ump));
        return 0;
    }
}
