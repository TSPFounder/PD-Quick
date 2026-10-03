using DWM.Shared.Configuration;
using System.Text.Json;

// No tool execution, raw SQL, Git commits or file replacement. The integrator applies reviewed metadata.
try
{
    if (args.Length < 3) throw new ArgumentException("Usage: ConfigurationCli <export|discover|apply|revisions|validate|begin-run|record-run|baseline|verify|history> <database> <project-id> [arguments]. See docs/configuration/README.md.");
    var store = new ConfigurationStore(args[1]); var d = store.Load(args[2]);
    string Arg(int n) => args.Length > n ? args[n] : throw new ArgumentException("Missing argument; see configuration documentation.");
    switch (args[0])
    {
        case "export": File.WriteAllText(Arg(3), ConfigurationJson.Serialize(d)); break;
        case "discover": store.Discover(d); File.WriteAllText(Arg(3), ConfigurationJson.Serialize(d)); break;
        case "apply":
            var proposal = ConfigurationJson.Parse(File.ReadAllText(Arg(3)));
            if (proposal.ProjectId != args[2]) throw new InvalidDataException("Proposal belongs to another project.");
            Console.WriteLine(ConfigurationJson.Serialize(store.Save(proposal, Arg(4)))); break;
        case "revisions": store.RecordRevisions(d); Console.WriteLine("Recorded file revisions."); break;
        case "validate":
            var issues = store.Validate(d); Console.WriteLine(ConfigurationJson.Serialize(issues));
            return issues.Any(i => i.Severity == "Error") ? 2 : 0;
        case "begin-run":
            var errors = store.Validate(d, false).Where(i => i.Severity == "Error").ToList();
            if (errors.Count != 0) throw new InvalidOperationException(ConfigurationJson.Serialize(errors));
            File.WriteAllText(Arg(3), ConfigurationJson.Serialize(new RunInputs(d.ProjectId, store.InputFingerprint(d)))); break;
        case "record-run":
            var inputs = JsonSerializer.Deserialize<RunInputs>(File.ReadAllText(Arg(3))) ?? throw new InvalidDataException("Run input token required.");
            if (inputs.ProjectId != d.ProjectId) throw new InvalidDataException("Run token belongs to another project.");
            Console.WriteLine(ConfigurationJson.Serialize(store.RecordRun(d, Arg(4), Arg(5), bool.Parse(Arg(6)), Arg(7), inputs.Fingerprint))); break;
        case "baseline": Console.WriteLine(ConfigurationJson.Serialize(store.CreateBaseline(d, Arg(3), Arg(4)))); break;
        case "verify": ConfigurationStore.VerifyBaseline(store.Baselines(d.ProjectId).Single(b => b.Id == Arg(3))); Console.WriteLine("Verified."); break;
        case "history": File.WriteAllText(Arg(3), store.RevisionHistory(d.ProjectId)); break;
        default: throw new ArgumentException("Unknown command.");
    }
    return 0;
}
catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
internal sealed record RunInputs(string ProjectId, string Fingerprint);
