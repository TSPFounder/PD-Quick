using System;
using System.IO;
using System.Collections.Generic;

namespace Applications
{
    public class AppFile
    {
        public static AppFile Create(Factories.AppFileKind kind, Factories.AppFileCreationContext context)
            => Factories.AppFileFactoryProvider.Create(kind, context);

        public AppFile()
        {
        }

        public ApplicationClass? Application { get; set; }

        public string Path { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Extension { get; set; } = string.Empty;

        public string Version { get; set; } = string.Empty;

        public Uri? MyURI { get; set; }

        public List<string> Section { get; set; } = new();
    }
}
