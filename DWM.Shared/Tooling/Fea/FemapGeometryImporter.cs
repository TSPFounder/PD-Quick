using System;
using System.IO;

namespace DWM.Shared.Tooling.Fea;

/// <summary>Imports STEP/STL into a new FEMAP model without closing existing models.</summary>
public sealed class FemapGeometryImporter
{
    private readonly Func<IFemapSession> _sessionFactory;
    public FemapGeometryImporter(Func<IFemapSession> sessionFactory) =>
        _sessionFactory = sessionFactory ?? throw new ArgumentNullException(nameof(sessionFactory));

    public string Import(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var extension = Path.GetExtension(fullPath).ToLowerInvariant();
        if (extension is not (".step" or ".stp" or ".stl"))
            throw new NotSupportedException("Choose a STEP (.step, .stp) or STL (.stl) file.");
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("The geometry file was not found.", fullPath);

        using var session = _sessionFactory();
        session.Detach(); // Leave the imported model available for interactive editing.
        session.Invoke("feAppVisible", true);
        // FEMAP 10.2 supports multiple model documents; this does not close the current one.
        RequireSuccess(session, "feFileNew");
        // Signatures from the installed FEMAP 10.2 API reference, sections 3.4.3.14/15.
        if (extension == ".stl")
            RequireSuccess(session, "feFileReadStl", false, fullPath, false, true, false, false, 0.000001);
        else
            RequireSuccess(session, "feFileReadStep", fullPath);

        try { RequireSuccess(session, "feViewRegenerate", 0); }
        catch (Exception ex)
        {
            return $"Imported {Path.GetFileName(fullPath)} into a new FEMAP model. Refresh the view in FEMAP: {ex.Message}";
        }
        return $"Imported {Path.GetFileName(fullPath)} into a new FEMAP model. Save the model in FEMAP to keep it.";
    }

    private static void RequireSuccess(IFemapSession session, string method, params object[] args)
    {
        var result = session.Invoke(method, args);
        if (result is null || !long.TryParse(result.ToString(), out var code) || code != FemapApiNames.Success)
            throw new FemapSessionException($"{method} returned {result ?? "no status"}; FEMAP did not complete the operation.");
    }
}
