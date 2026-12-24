namespace Happie.E2ETests.Infrastructure;

/// <summary>Shares one running app and browser between all end-to-end test classes.</summary>
[CollectionDefinition(Name)]
public class AppCollection : ICollectionFixture<HappieAppFixture>
{
    public const string Name = "App";
}
