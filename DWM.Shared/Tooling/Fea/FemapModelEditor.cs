using System;
using System.Collections.Generic;
using System.IO;

namespace DWM.Shared.Tooling.Fea
{
    /// <summary>Opens a Nastran deck in FEMAP and leaves FEMAP open for interactive editing.</summary>
    public sealed class FemapModelEditor
    {
        private readonly Func<IFemapSession> _sessionFactory;
        private readonly FemapApiNames _api;

        public FemapModelEditor(Func<IFemapSession> sessionFactory, FemapApiNames? api = null)
        {
            _sessionFactory = sessionFactory ?? throw new ArgumentNullException(nameof(sessionFactory));
            _api = api ?? new FemapApiNames();
        }

        public string Open(string deckPath)
        {
            if (string.IsNullOrWhiteSpace(deckPath))
                throw new ArgumentException("A FEMAP deck path is required.", nameof(deckPath));

            var fullPath = Path.GetFullPath(deckPath);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("The FEMAP deck was not found.", fullPath);

            var extension = Path.GetExtension(fullPath);
            if (!extension.Equals(".dat", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".bdf", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".nas", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException($"FEMAP deck editing supports .dat, .bdf, and .nas files, not '{extension}'.");

            using var session = _sessionFactory();

            // The handoff is complete only if FEMAP remains alive after this COM client exits.
            session.Detach();
            try { session.Invoke(_api.SetVisible, true); } catch (Exception) { }

            // Edit follows FEMAP's File > Open workflow. In FEMAP 10.2 this method starts a
            // model and loads supported analysis formats. The lower-level
            // feFileReadNastran import is reserved for the model-plus-results workflow; when
            // used as File > Open it can make FEMAP's server throw RPC_E_SERVERFAULT.
            var acceptedVia = OpenModel(session, _api.OpenModel, fullPath);

            foreach (var refresh in _api.RefreshUi)
            {
                try { session.Invoke(refresh); } catch (Exception) { }
            }

            return acceptedVia;
        }

        private static string OpenModel(
            IFemapSession session, IReadOnlyList<FemapCallShape> shapes, string path)
        {
            var attempts = new List<string>();
            foreach (var shape in shapes)
            {
                try
                {
                    var status = session.Invoke(shape.Method, shape.Args(path));
                    if (IsSuccess(status))
                        return $"{shape.Signature} returned {status ?? "(null)"}";

                    attempts.Add($"{shape.Signature} returned {status}, not {FemapApiNames.Success}");
                }
                catch (Exception ex)
                {
                    attempts.Add($"{shape.Signature}: {FirstLine(ex.Message)}");
                }
            }

            throw new FemapSessionException(
                "FEMAP could not open the selected deck. Attempts:\n  " +
                string.Join("\n  ", attempts));
        }

        private static bool IsSuccess(object? status)
        {
            if (status is null) return true;
            try { return Convert.ToInt64(status) == FemapApiNames.Success; }
            catch (Exception) { return true; }
        }

        private static string FirstLine(string message)
        {
            var index = message.IndexOf('\n');
            return index < 0 ? message : message[..index];
        }
    }
}
