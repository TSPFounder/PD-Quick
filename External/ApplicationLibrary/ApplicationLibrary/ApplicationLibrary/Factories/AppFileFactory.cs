using System;

namespace Applications.Factories
{
    public interface IAppFileFactory
    {
        AppFile Create(AppFileCreationContext context);
    }

    public abstract class AppFileFactory : IAppFileFactory
    {
        public AppFile Create(AppFileCreationContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var file = CreateCore(context);
            context.ApplyTo(file);
            return file;
        }

        protected abstract AppFile CreateCore(AppFileCreationContext context);
    }
}
