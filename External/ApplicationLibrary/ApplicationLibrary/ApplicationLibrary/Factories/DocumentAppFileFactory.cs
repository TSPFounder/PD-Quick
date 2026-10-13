namespace Applications.Factories
{
    public sealed class DocumentAppFileFactory : AppFileFactory
    {
        protected override AppFile CreateCore(AppFileCreationContext context)
        {
            return new AppDocument();
        }
    }
}
