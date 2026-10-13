using System;
using System.Collections.Generic;

namespace Applications.Factories
{
    public static class AppFileFactoryProvider
    {
        private static readonly object _sync = new();

        private static readonly Dictionary<AppFileKind, IAppFileFactory> _factories = new()
        {
            { AppFileKind.Generic, new GenericAppFileFactory() },
            { AppFileKind.Document, new DocumentAppFileFactory() }
        };

        public static IAppFileFactory GetFactory(AppFileKind kind)
        {
            lock (_sync)
            {
                if (_factories.TryGetValue(kind, out var factory))
                {
                    return factory;
                }
            }

            throw new InvalidOperationException($"Factory for {kind} has not been registered.");
        }

        public static void RegisterFactory(AppFileKind kind, IAppFileFactory factory)
        {
            ArgumentNullException.ThrowIfNull(factory);

            lock (_sync)
            {
                _factories[kind] = factory;
            }
        }

        public static AppFile Create(AppFileKind kind, AppFileCreationContext context)
        {
            var factory = GetFactory(kind);
            return factory.Create(context);
        }
    }
}
