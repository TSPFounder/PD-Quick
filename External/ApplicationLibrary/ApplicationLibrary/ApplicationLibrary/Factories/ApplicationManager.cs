using System;
using System.Collections.Generic;
using Applications;
using Applications.Factories;

namespace Applications
{
    public class ApplicationManager
    {
        private readonly List<ApplicationClass> _managedApplications = new();
        private readonly List<AppFile> _trackedFiles = new();

        public IReadOnlyList<ApplicationClass> ManagedApplications => _managedApplications;
        
        public IReadOnlyList<AppFile> TrackedFiles => _trackedFiles;

        public ApplicationManager()
        {
        }

        public void RegisterApplication(ApplicationClass application)
        {
            ArgumentNullException.ThrowIfNull(application);

            if (!_managedApplications.Contains(application))
            {
                _managedApplications.Add(application);
            }
        }

        public AppFile CreateGenericFile(string name, string path, string extension, ApplicationClass? associatedApp = null)
        {
            var context = new AppFileCreationContext
            {
                Name = name,
                Path = path,
                Extension = extension,
                Application = associatedApp
            };

            var file = AppFileFactoryProvider.Create(AppFileKind.Generic, context);
            TrackFile(file, associatedApp);

            return file;
        }

        public AppDocument CreateDocument(
            string name, 
            string path, 
            string title, 
            AppDocument.DocumentTypeEnum documentType = AppDocument.DocumentTypeEnum.Other, 
            ApplicationClass? associatedApp = null)
        {
            var context = new DocumentAppFileCreationContext
            {
                Name = name,
                Path = path,
                Extension = ".docx", // Defaulting extension for standard document
                Title = title,
                DocumentType = documentType,
                FileType = AppDocument.DocumentFileTypeEnum.Word,
                Application = associatedApp,
                Status = AppDocument.Status.Working
            };

            var document = (AppDocument)AppFileFactoryProvider.Create(AppFileKind.Document, context);
            TrackFile(document, associatedApp);

            return document;
        }

        private void TrackFile(AppFile file, ApplicationClass? application)
        {
            _trackedFiles.Add(file);

            if (application != null && !application.AppFiles.Contains(file))
            {
                application.AppFiles.Add(file);
            }
        }
    }
}
