using System;
using System.Collections.Generic;

namespace Applications.Factories
{
    public enum AppFileKind
    {
        Generic,
        Document
    }

    public class AppFileCreationContext
    {
        public ApplicationClass? Application { get; set; }

        public string Path { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Extension { get; set; } = string.Empty;

        public string Version { get; set; } = string.Empty;

        public Uri? Uri { get; set; }

        public IList<string> Sections { get; set; } = new List<string>();

        public Action<AppFile>? Configure { get; set; }

        public virtual void ApplyTo(AppFile file)
        {
            ArgumentNullException.ThrowIfNull(file);

            file.Application = Application;
            file.Path = Path;
            file.Name = Name;
            file.Extension = Extension;
            file.Version = Version;
            file.MyURI = Uri;
            file.Section = new List<string>(Sections);
            Configure?.Invoke(file);
        }
    }

    public sealed class DocumentAppFileCreationContext : AppFileCreationContext
    {
        public string Title { get; set; } = string.Empty;

        public string SubTitle { get; set; } = string.Empty;

        public AppDocument.DocumentTypeEnum DocumentType { get; set; } = AppDocument.DocumentTypeEnum.Other;

        public AppDocument.DocumentFileTypeEnum FileType { get; set; } = AppDocument.DocumentFileTypeEnum.Word;

        public AppDocument.Status Status { get; set; } = AppDocument.Status.Working;

        public override void ApplyTo(AppFile file)
        {
            base.ApplyTo(file);

            if (file is AppDocument document)
            {
                document.Title = Title;
                document.SubTitle = SubTitle;
                document.DocumentType = DocumentType;
                document.FileType = FileType;
                document.UpdateRevision(document.Revision, Status);
            }
        }
    }
}
