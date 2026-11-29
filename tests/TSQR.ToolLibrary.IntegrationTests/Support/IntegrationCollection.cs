namespace TSQR.ToolLibrary.IntegrationTests.Support;

[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<ToolLibraryApiFixture>
{
    public const string Name = "tool-library-api";
}
