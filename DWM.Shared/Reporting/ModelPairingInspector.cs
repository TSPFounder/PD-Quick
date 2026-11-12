using DWM.Shared.Integrations;
using DWM.Shared.Matlab;

namespace DWM.Shared.Reporting;

public enum ModelPairingKind { StateMachine, InternalBlock, Class, Sequence }

public sealed record ModelPairingTarget(string Label, string Locator, string Path);

public static class ModelPairingInspector
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static ModelPairingKind? Classify(string nativeDiagramType)
    {
        var name = string.Concat(nativeDiagramType.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        if (name is "statemachine" or "statemachinediagram" or "umlstatemachinediagram" or "sysmlstatemachinediagram")
            return ModelPairingKind.StateMachine;
        if (name is "internalblock" or "internalblockdiagram" or "sysmlinternalblockdiagram")
            return ModelPairingKind.InternalBlock;
        if (name is "class" or "classdiagram" or "umlclassdiagram")
            return ModelPairingKind.Class;
        if (name is "sequence" or "sequencediagram" or "umlsequencediagram" or "sysmlsequencediagram")
            return ModelPairingKind.Sequence;
        return null;
    }

    public static async Task<IReadOnlyList<ModelPairingTarget>> InspectAsync(string modelPath,
        ModelPairingKind kind, MatlabInstallation installation, string toolsDirectory)
    {
        if (installation.Release != "R2025b")
            throw new InvalidOperationException("Select MATLAB R2025b for this project to inspect model targets. Existing links remain available for manual review.");
        if (!File.Exists(modelPath) || Path.GetExtension(modelPath).ToLowerInvariant() is not (".slx" or ".mdl"))
            throw new FileNotFoundException("Choose a saved Simulink or System Composer model.", modelPath);
        if (!File.Exists(Path.Combine(toolsDirectory, "pdqInspectPairing.m")))
            throw new FileNotFoundException("The MATLAB pairing helper is missing.");
        installation.Validate();

        await Gate.WaitAsync();
        try
        {
            return await Task.Run(() =>
            {
                using var session = new MatlabComSession(allowLaunch: true, progId: installation.ProgId);
                installation.VerifySession(session);
                const string resultVariable = "pdq_pairing_result";
                var command = $"{resultVariable} = ''; addpath({MatlabStageService.MatlabLiteral(toolsDirectory)}); " +
                    $"{resultVariable} = pdqInspectPairing({MatlabStageService.MatlabLiteral(modelPath)}, '{kind}');";
                session.Execute(MatlabStageService.BuildGuardedCommand(command));
                var error = session.GetCharArray(MatlabStageService.ErrorSentinel);
                if (!string.IsNullOrWhiteSpace(error)) throw new InvalidOperationException(error);
                var result = session.GetCharArray(resultVariable);
                return IntegrationJson.Read<ModelPairingTarget[]>(result);
            });
        }
        finally { Gate.Release(); }
    }

    public static ModelPairingTarget? Resolve(IEnumerable<ModelPairingTarget> targets, string locator)
    {
        var matches = targets.Where(target => target.Locator == locator || target.Path == locator).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}
