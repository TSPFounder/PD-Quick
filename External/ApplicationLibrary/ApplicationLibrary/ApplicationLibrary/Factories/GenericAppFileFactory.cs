namespace Applications.Factories
{
    public sealed class GenericAppFileFactory : AppFileFactory
    {
        protected override AppFile CreateCore(AppFileCreationContext context) => new AppFile();
    }
}
