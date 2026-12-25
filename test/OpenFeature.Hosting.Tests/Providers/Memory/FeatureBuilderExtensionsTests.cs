using Microsoft.Extensions.DependencyInjection;
using OpenFeature.Constant;
using OpenFeature.Hosting.Providers.Memory;
using OpenFeature.Model;
using OpenFeature.Providers.Memory;

namespace OpenFeature.Hosting.Tests.Providers.Memory;

public class FeatureBuilderExtensionsTests
{
    [Fact]
    public void AddInMemoryProvider_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider();

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetService<FeatureProvider>();
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);
    }

    [Fact]
    public async Task AddInMemoryProvider_WithFlags_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        var builder = new OpenFeatureBuilder(services);
        Func<EvaluationContext, string> enableForAlphaGroup = ctx => ctx.GetValue("group").AsString == "alpha" ? "on" : "off";
        var flags = new Dictionary<string, Flag>
        {
            { "feature1", new Flag<bool>(new Dictionary<string, bool> { { "on", true }, { "off", false } }, "on") },
            { "feature2", new Flag<bool>(new Dictionary<string, bool> { { "on", true }, { "off", false } }, "on", enableForAlphaGroup) }
        };

        // Act
        builder.AddInMemoryProvider((sp) => flags);

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetService<FeatureProvider>();
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);

        var result = await featureProvider.ResolveBooleanValueAsync("feature1", false, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Value);
    }

    [Fact]
    public void AddInMemoryProvider_WithNullFlagsFactory_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider((sp) => null);

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetService<FeatureProvider>();
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);
    }

    [Fact]
    public void AddInMemoryProvider_WithNullConfigure_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider((Action<IDictionary<string, Flag>>?)null);

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetService<FeatureProvider>();
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);
    }

    [Fact]
    public void AddInMemoryProvider_WithDomain_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider("domain");

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetKeyedService<FeatureProvider>("domain");
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);
    }

    [Fact]
    public async Task AddInMemoryProvider_WithDomainAndFlags_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        var builder = new OpenFeatureBuilder(services);
        Func<EvaluationContext, string> enableForAlphaGroup = ctx => ctx.GetValue("group").AsString == "alpha" ? "on" : "off";
        var flags = new Dictionary<string, Flag>
        {
            { "feature1", new Flag<bool>(new Dictionary<string, bool> { { "on", true }, { "off", false } }, "on") },
            { "feature2", new Flag<bool>(new Dictionary<string, bool> { { "on", true }, { "off", false } }, "off", enableForAlphaGroup) }
        };

        // Act
        builder.AddInMemoryProvider("domain", (sp) => flags);

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetKeyedService<FeatureProvider>("domain");
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);

        var context = EvaluationContext.Builder().Set("group", "alpha").Build();
        var result = await featureProvider.ResolveBooleanValueAsync("feature2", false, context, TestContext.Current.CancellationToken);
        Assert.True(result.Value);
    }

    [Fact]
    public void AddInMemoryProvider_WithDomainAndNullFlagsFactory_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider("domain", (sp) => null);

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetKeyedService<FeatureProvider>("domain");
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);
    }

    [Fact]
    public async Task AddInMemoryProvider_WithOptions_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddOptions<InMemoryProviderOptions>()
            .Configure((opts) =>
            {
                opts.Flags = new Dictionary<string, Flag>
                {
                    { "new-feature", new Flag<bool>(new Dictionary<string, bool> { { "on", true }, { "off", false } }, "off") },
                };
            });

        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider();

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetService<FeatureProvider>();
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);

        var result = await featureProvider.ResolveBooleanValueAsync("new-feature", true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(result.Value);
    }

    [Fact]
    public async Task AddInMemoryProvider_WithDomainAndOptions_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddOptions<InMemoryProviderOptions>("domain-name")
            .Configure((opts) =>
            {
                opts.Flags = new Dictionary<string, Flag>
                {
                    { "new-feature", new Flag<bool>(new Dictionary<string, bool> { { "on", true }, { "off", false } }, "off") },
                };
            });

        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider("domain-name");

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetKeyedService<FeatureProvider>("domain-name");
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);

        var result = await featureProvider.ResolveBooleanValueAsync("new-feature", true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(result.Value);
    }

    [Fact]
    public void AddInMemoryProvider_WithDomainAndNullOptions_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddOptions<InMemoryProviderOptions>("domain-name")
            .Configure((opts) =>
            {
                opts.Flags = null;
            });

        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider("domain-name");

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetKeyedService<FeatureProvider>("domain-name");
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);
    }

    [Fact]
    public void AddInMemoryProvider_WithDomainAndNullConfigure_AddsProvider()
    {
        // Arrange
        var services = new ServiceCollection();

        var builder = new OpenFeatureBuilder(services);

        // Act
        builder.AddInMemoryProvider("domain-name", (Action<IDictionary<string, Flag>>?)null);

        // Assert
        using var provider = services.BuildServiceProvider();

        var featureProvider = provider.GetKeyedService<FeatureProvider>("domain-name");
        Assert.NotNull(featureProvider);
        Assert.IsType<InMemoryProvider>(featureProvider);
    }

    [Fact]
    public async Task AddInMemoryProvider_ServesFlagsAfterLifecycleInitialization()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOpenFeature(featureBuilder => featureBuilder.AddInMemoryProvider(flags =>
            flags["my-flag"] = new Flag<bool>(new Dictionary<string, bool> { { "on", true }, { "off", false } }, "on")));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        // Act
        await provider.GetRequiredService<IFeatureLifecycleManager>().EnsureInitializedAsync(TestContext.Current.CancellationToken);

        // Assert
        using var scope = provider.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<IFeatureClient>();
        var details = await client.GetBooleanDetailsAsync("my-flag", false, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(details.Value);
        Assert.Equal(ErrorType.None, details.ErrorType);
        Assert.Equal("InMemory", provider.GetRequiredService<Api>().GetProviderMetadata()?.Name);
    }

    [Fact]
    public async Task AddInMemoryProvider_WithDomain_ServesFlagsAfterLifecycleInitialization()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOpenFeature(featureBuilder => featureBuilder.AddInMemoryProvider("billing", flags =>
            flags["my-flag"] = new Flag<bool>(new Dictionary<string, bool> { { "on", true }, { "off", false } }, "on")));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        // Act
        await provider.GetRequiredService<IFeatureLifecycleManager>().EnsureInitializedAsync(TestContext.Current.CancellationToken);

        // Assert
        using var scope = provider.CreateScope();
        var client = scope.ServiceProvider.GetRequiredKeyedService<IFeatureClient>("billing");
        var details = await client.GetBooleanDetailsAsync("my-flag", false, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(details.Value);
        Assert.Equal(ErrorType.None, details.ErrorType);
        Assert.Equal("InMemory", provider.GetRequiredService<Api>().GetProviderMetadata("billing")?.Name);
    }
}
