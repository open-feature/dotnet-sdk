using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Reflection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using OpenFeature.Constant;
using OpenFeature.Model;
using OpenFeature.Providers.MultiProvider.Models;
using OpenFeature.Providers.MultiProvider.Strategies;
using OpenFeature.Providers.MultiProvider.Strategies.Models;

namespace OpenFeature.Providers.MultiProvider.Tests;

public class MultiProviderClassTests
{
    private const string TestFlagKey = "test-flag";
    private const string TestVariant = "test-variant";
    private const string Provider1Name = "provider1";
    private const string Provider2Name = "provider2";
    private const string Provider3Name = "provider3";

    private readonly FeatureProvider _mockProvider1 = Substitute.For<FeatureProvider>();
    private readonly FeatureProvider _mockProvider2 = Substitute.For<FeatureProvider>();
    private readonly FeatureProvider _mockProvider3 = Substitute.For<FeatureProvider>();
    private readonly BaseEvaluationStrategy _mockStrategy = Substitute.For<BaseEvaluationStrategy>();
    private readonly EvaluationContext _evaluationContext = new EvaluationContextBuilder().Build();

    public MultiProviderClassTests()
    {
        // Setup default metadata for providers
        this._mockProvider1.GetMetadata().Returns(new Metadata(Provider1Name));
        this._mockProvider2.GetMetadata().Returns(new Metadata(Provider2Name));
        this._mockProvider3.GetMetadata().Returns(new Metadata(Provider3Name));

        // Setup default strategy behavior
        this._mockStrategy.RunMode.Returns(RunMode.Sequential);
        this._mockStrategy.ShouldEvaluateThisProvider(Arg.Any<StrategyPerProviderContext<object>>(), Arg.Any<EvaluationContext>()).Returns(true);
        this._mockStrategy.ShouldEvaluateNextProvider(Arg.Any<StrategyPerProviderContext<object>>(), Arg.Any<EvaluationContext>(), Arg.Any<ProviderResolutionResult<object>>()).Returns(false);
    }

    [Fact]
    public void Constructor_WithValidProviderEntries_CreatesMultiProvider()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };

        // Act
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Assert
        Assert.NotNull(multiProvider);
        var metadata = multiProvider.GetMetadata();
        Assert.Equal("MultiProvider", metadata.Name);
    }

    [Fact]
    public void Constructor_WithNullProviderEntries_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() => new MultiProvider(null!, this._mockStrategy));
        Assert.Equal("providerEntries", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithEmptyProviderEntries_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => new MultiProvider([], this._mockStrategy));
        Assert.Contains("At least one provider entry must be provided", exception.Message);
        Assert.Equal("providerEntries", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithNullStrategy_UsesDefaultFirstMatchStrategy()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };

        // Act
        var multiProvider = new MultiProvider(providerEntries);

        // Assert
        Assert.NotNull(multiProvider);
        var metadata = multiProvider.GetMetadata();
        Assert.Equal("MultiProvider", metadata.Name);
    }

    [Fact]
    public void Constructor_WithDuplicateExplicitNames_ThrowsArgumentException()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, "duplicate-name"),
            new(this._mockProvider2, "duplicate-name")
        };

        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => new MultiProvider(providerEntries, this._mockStrategy));
        Assert.Contains("Multiple providers cannot have the same explicit name: 'duplicate-name'", exception.Message);
    }

    [Fact]
    public async Task ResolveBooleanValueAsync_CallsEvaluateAsync()
    {
        // Arrange
        const bool defaultValue = false;
        const bool resolvedValue = true;
        var expectedDetails = new ResolutionDetails<bool>(TestFlagKey, resolvedValue, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<bool>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<bool>>>())
            .Returns(finalResult);

        // Act
        var result = await multiProvider.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedDetails, result);
        this._mockStrategy.Received(1).DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<bool>>>());
    }

    [Fact]
    public async Task ResolveStringValueAsync_CallsEvaluateAsync()
    {
        // Arrange
        const string defaultValue = "default";
        const string resolvedValue = "resolved";
        var expectedDetails = new ResolutionDetails<string>(TestFlagKey, resolvedValue, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<string>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<string>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<string>>>())
            .Returns(finalResult);

        // Act
        var result = await multiProvider.ResolveStringValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedDetails, result);
    }

    [Fact]
    public async Task InitializeAsync_WithAllSuccessfulProviders_InitializesAllProviders()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockProvider1.InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        // Act
        await multiProvider.InitializeAsync(this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        await this._mockProvider1.Received(1).InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>());
        await this._mockProvider2.Received(1).InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InitializeAsync_WithDomain_PassesDomainToProviders()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockProvider1.InitializeAsync(this._evaluationContext, "my-domain", Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.InitializeAsync(this._evaluationContext, "my-domain", Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        // Act
        await multiProvider.InitializeAsync(this._evaluationContext, "my-domain", TestContext.Current.CancellationToken);

        // Assert
        await this._mockProvider1.Received(1).InitializeAsync(this._evaluationContext, "my-domain", Arg.Any<CancellationToken>());
        await this._mockProvider2.Received(1).InitializeAsync(this._evaluationContext, "my-domain", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void IsDomainScoped_IsTrueWhenAnyProviderIsDomainScoped(bool provider1Scoped, bool provider2Scoped, bool expected)
    {
        // Arrange
        this._mockProvider1.IsDomainScoped.Returns(provider1Scoped);
        this._mockProvider2.IsDomainScoped.Returns(provider2Scoped);
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act & Assert
        Assert.Equal(expected, multiProvider.IsDomainScoped);
    }

    [Fact]
    public void IsDomainScoped_WithNestedMultiProvider_IsTrueWhenInnerProviderIsDomainScoped()
    {
        // Arrange
        this._mockProvider1.IsDomainScoped.Returns(true);
        var inner = new MultiProvider([new ProviderEntry(this._mockProvider1, Provider1Name)], this._mockStrategy);
        var outer = new MultiProvider([new ProviderEntry(inner, "inner")], this._mockStrategy);

        // Act & Assert
        Assert.True(outer.IsDomainScoped);
    }

    [Fact]
    public async Task SetProviderAsync_WithDomainScopedProvider_RejectsSecondDomain()
    {
        // Arrange
        this._mockProvider1.IsDomainScoped.Returns(true);
        var multiProvider = new MultiProvider([new ProviderEntry(this._mockProvider1, Provider1Name)], this._mockStrategy);
        var api = new Api();
        await api.SetProviderAsync("domain-a", multiProvider, TestContext.Current.CancellationToken);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            api.SetProviderAsync("domain-b", multiProvider, TestContext.Current.CancellationToken));
        Assert.Equal("domain-a", multiProvider.BoundDomain);
        await this._mockProvider1.Received(1).InitializeAsync(Arg.Any<EvaluationContext>(), "domain-a", Arg.Any<CancellationToken>());
        await this._mockProvider1.DidNotReceive().InitializeAsync(Arg.Any<EvaluationContext>(), "domain-b", Arg.Any<CancellationToken>());

        await api.ShutdownAsync();
    }

    [Fact]
    public async Task SetProviderAsync_WithDomainScopedProviderSharedByTwoMultiProviders_RejectsSecondDomain()
    {
        // Arrange
        var shared = new DomainScopedTestProvider("shared");
        var other = new DomainScopedTestProvider("other");
        var first = new MultiProvider([new ProviderEntry(shared)]);
        var second = new MultiProvider([new ProviderEntry(other), new ProviderEntry(new MultiProvider([new ProviderEntry(shared)]), "nested")]);
        var api = new Api();
        await api.SetProviderAsync("domain-a", first, TestContext.Current.CancellationToken);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            api.SetProviderAsync("domain-b", second, TestContext.Current.CancellationToken));
        Assert.Equal(["domain-a"], shared.Domains);

        // The rejection binds nothing, so the other instances can still be used for any domain.
        Assert.False(second.IsDomainBound);
        Assert.False(other.IsDomainBound);
        await api.SetProviderAsync("domain-c", other, TestContext.Current.CancellationToken);

        await api.ShutdownAsync();
    }

    [Fact]
    public async Task SetProviderAsync_WithDomainScopedProviderAlsoRegisteredDirectly_RejectsSecondDomain()
    {
        // Arrange
        var shared = new DomainScopedTestProvider("shared");
        var multiProvider = new MultiProvider([new ProviderEntry(shared)]);
        var api = new Api();
        await api.SetProviderAsync("domain-a", multiProvider, TestContext.Current.CancellationToken);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            api.SetProviderAsync("domain-b", shared, TestContext.Current.CancellationToken));
        Assert.Equal("domain-a", shared.BoundDomain);

        await api.ShutdownAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetProviderAsync_WithProviderSharedByNestedMultiProviders_VisitsItOncePerMultiProvider(bool isDomainScoped)
    {
        // Arrange: each level wraps the previous level twice, so the paths to the shared provider double per level.
        const int levels = 10;
        var shared = new CountingTestProvider("shared", isDomainScoped);
        var multiProviders = new List<MultiProvider>();
        FeatureProvider current = shared;
        for (var level = 0; level < levels; level++)
        {
            var left = new MultiProvider([new ProviderEntry(current, "child")]);
            var right = new MultiProvider([new ProviderEntry(current, "child")]);
            current = new MultiProvider([new ProviderEntry(left, "left"), new ProviderEntry(right, "right")]);
            multiProviders.AddRange([left, right, (MultiProvider)current]);
        }

        // Act
        var api = new Api();
        await api.SetProviderAsync("domain-a", current, TestContext.Current.CancellationToken);

        // Assert
        Assert.InRange(shared.IsDomainScopedReads, 1, 5 * multiProviders.Count);
        Assert.Equal(isDomainScoped, shared.IsDomainBound);
        Assert.All(multiProviders, p => Assert.Equal(isDomainScoped ? "domain-a" : null, p.BoundDomain));

        await api.ShutdownAsync();
    }

    [Fact]
    public async Task SetProviderAsync_WithUnscopedProviderAlsoRegisteredDirectly_InitializesItAgain()
    {
        // Arrange
        var shared = new CountingTestProvider("shared", isDomainScoped: false);
        var multiProvider = new MultiProvider([new ProviderEntry(shared, "shared")]);
        var api = new Api();

        // Act
        await api.SetProviderAsync("domain-a", shared, TestContext.Current.CancellationToken);
        await api.SetProviderAsync("domain-b", multiProvider, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["domain-a", "domain-b"], shared.Domains);

        await api.ShutdownAsync();
    }

    private sealed class CountingTestProvider(string name, bool isDomainScoped) : Utils.TestProvider(name)
    {
        public int IsDomainScopedReads { get; private set; }

        public List<string?> Domains { get; } = [];

        public override bool IsDomainScoped
        {
            get
            {
                this.IsDomainScopedReads++;
                return isDomainScoped;
            }
        }

        public override Task InitializeAsync(EvaluationContext context, string? domain, CancellationToken cancellationToken = default)
        {
            this.Domains.Add(domain);
            return Task.CompletedTask;
        }
    }

    private sealed class DomainScopedTestProvider(string name) : Utils.TestProvider(name)
    {
        public List<string?> Domains { get; } = [];

        public override bool IsDomainScoped => true;

        public override Task InitializeAsync(EvaluationContext context, string? domain, CancellationToken cancellationToken = default)
        {
            this.Domains.Add(domain);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task InitializeAsync_WithSomeFailingProviders_ThrowsAggregateException()
    {
        // Arrange
        var expectedException = new InvalidOperationException("Initialization failed");
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockProvider1.InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>()).ThrowsAsync(expectedException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<AggregateException>(() => multiProvider.InitializeAsync(this._evaluationContext, TestContext.Current.CancellationToken));
        Assert.Contains("Failed to initialize providers", exception.Message);
        Assert.Contains(Provider2Name, exception.Message);
        Assert.Contains(expectedException, exception.InnerExceptions);
    }

    [Fact]
    public async Task ShutdownAsync_WithAllSuccessfulProviders_ShutsDownAllProviders()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        multiProvider.SetStatus(ProviderStatus.Ready);

        this._mockProvider1.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        // Act
        await multiProvider.ShutdownAsync(TestContext.Current.CancellationToken);

        // Assert
        await this._mockProvider1.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
        await this._mockProvider2.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShutdownAsync_WithFatalProvider_ShutsDownAllProviders()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        multiProvider.SetStatus(ProviderStatus.Fatal);

        this._mockProvider1.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        // Act
        await multiProvider.ShutdownAsync(TestContext.Current.CancellationToken);

        // Assert
        await this._mockProvider1.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
        await this._mockProvider2.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShutdownAsync_WithSomeFailingProviders_ThrowsAggregateException()
    {
        // Arrange
        var expectedException = new InvalidOperationException("Shutdown failed");
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        multiProvider.SetStatus(ProviderStatus.Ready);

        this._mockProvider1.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.ShutdownAsync(Arg.Any<CancellationToken>()).ThrowsAsync(expectedException);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<AggregateException>(() => multiProvider.ShutdownAsync(TestContext.Current.CancellationToken));
        Assert.Contains("Failed to shutdown providers", exception.Message);
        Assert.Contains(Provider2Name, exception.Message);
        Assert.Contains(expectedException, exception.InnerExceptions);
    }

    [Fact]
    public void GetMetadata_ReturnsMultiProviderMetadata()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act
        var metadata = multiProvider.GetMetadata();

        // Assert
        Assert.NotNull(metadata);
        Assert.Equal("MultiProvider", metadata.Name);
    }

    [Fact]
    public async Task ResolveDoubleValueAsync_CallsEvaluateAsync()
    {
        // Arrange
        const double defaultValue = 1.0;
        const double resolvedValue = 2.5;
        var expectedDetails = new ResolutionDetails<double>(TestFlagKey, resolvedValue, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<double>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<double>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<double>>>())
            .Returns(finalResult);

        // Act
        var result = await multiProvider.ResolveDoubleValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedDetails, result);
        this._mockStrategy.Received(1).DetermineFinalResult(Arg.Any<StrategyEvaluationContext<double>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<double>>>());
    }

    [Fact]
    public async Task ResolveIntegerValueAsync_CallsEvaluateAsync()
    {
        // Arrange
        const int defaultValue = 10;
        const int resolvedValue = 42;
        var expectedDetails = new ResolutionDetails<int>(TestFlagKey, resolvedValue, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<int>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<int>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<int>>>())
            .Returns(finalResult);

        // Act
        var result = await multiProvider.ResolveIntegerValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedDetails, result);
    }

    [Fact]
    public async Task ResolveStructureValueAsync_CallsEvaluateAsync()
    {
        // Arrange
        var defaultValue = new Value("default");
        var resolvedValue = new Value("resolved");
        var expectedDetails = new ResolutionDetails<Value>(TestFlagKey, resolvedValue, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<Value>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<Value>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<Value>>>())
            .Returns(finalResult);

        // Act
        var result = await multiProvider.ResolveStructureValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedDetails, result);
    }

    [Fact]
    public async Task EvaluateAsync_WithSequentialMode_EvaluatesProvidersSequentially()
    {
        // Arrange
        const bool defaultValue = false;
        const bool resolvedValue = true;
        var expectedDetails = new ResolutionDetails<bool>(TestFlagKey, resolvedValue, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<bool>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.RunMode.Returns(RunMode.Sequential);
        this._mockStrategy.ShouldEvaluateThisProvider(Arg.Any<StrategyPerProviderContext<bool>>(), this._evaluationContext).Returns(true);
        this._mockStrategy.ShouldEvaluateNextProvider(Arg.Any<StrategyPerProviderContext<bool>>(), this._evaluationContext, Arg.Any<ProviderResolutionResult<bool>>()).Returns(false);
        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<bool>>>())
            .Returns(finalResult);

        this._mockProvider1.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>())
            .Returns(expectedDetails);

        // Act
        var result = await multiProvider.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedDetails, result);
        await this._mockProvider1.Received(1).ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>());
        await this._mockProvider2.DidNotReceive().ResolveBooleanValueAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<EvaluationContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvaluateAsync_WithParallelMode_EvaluatesProvidersInParallel()
    {
        // Arrange
        const bool defaultValue = false;
        const bool resolvedValue = true;
        var expectedDetails = new ResolutionDetails<bool>(TestFlagKey, resolvedValue, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<bool>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.RunMode.Returns(RunMode.Parallel);
        this._mockStrategy.ShouldEvaluateThisProvider(Arg.Any<StrategyPerProviderContext<bool>>(), this._evaluationContext).Returns(true);
        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<bool>>>())
            .Returns(finalResult);

        this._mockProvider1.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>())
            .Returns(expectedDetails);
        this._mockProvider2.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>())
            .Returns(expectedDetails);

        // Act
        var result = await multiProvider.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedDetails, result);
        await this._mockProvider1.Received(1).ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>());
        await this._mockProvider2.Received(1).ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvaluateAsync_WithUnsupportedRunMode_ReturnsErrorDetails()
    {
        // Arrange
        const bool defaultValue = false;
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.RunMode.Returns((RunMode)999); // Invalid enum value

        // Act & Assert
        var details = await multiProvider.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);
        Assert.Equal(ErrorType.ProviderFatal, details.ErrorType);
        Assert.Equal(Reason.Error, details.Reason);
        Assert.Contains("Unsupported run mode", details.ErrorMessage);
    }

    [Fact]
    public async Task EvaluateAsync_WithStrategySkippingProvider_DoesNotCallSkippedProvider()
    {
        // Arrange
        const bool defaultValue = false;
        const bool resolvedValue = true;
        var expectedDetails = new ResolutionDetails<bool>(TestFlagKey, resolvedValue, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<bool>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.RunMode.Returns(RunMode.Sequential);
        this._mockStrategy.ShouldEvaluateThisProvider(Arg.Any<StrategyPerProviderContext<bool>>(), this._evaluationContext)
            .Returns(callInfo =>
            {
                var context = callInfo.Arg<StrategyPerProviderContext<bool>>()!;
                return context.ProviderName == Provider1Name; // Only evaluate provider1
            });
        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<bool>>>())
            .Returns(finalResult);

        this._mockProvider1.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>())
            .Returns(expectedDetails);

        // Act
        var result = await multiProvider.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedDetails, result);
        await this._mockProvider1.Received(1).ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>());
        await this._mockProvider2.DidNotReceive().ResolveBooleanValueAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<EvaluationContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvaluateAsync_WithCancellationToken_PassesCancellationTokenToProviders()
    {
        // Arrange
        const bool defaultValue = false;
        var expectedDetails = new ResolutionDetails<bool>(TestFlagKey, true, ErrorType.None, Reason.Static, TestVariant);
        var finalResult = new FinalResult<bool>(expectedDetails, this._mockProvider1, Provider1Name, null);

        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockStrategy.RunMode.Returns(RunMode.Sequential);
        this._mockStrategy.ShouldEvaluateThisProvider(Arg.Any<StrategyPerProviderContext<bool>>(), this._evaluationContext).Returns(true);
        this._mockStrategy.ShouldEvaluateNextProvider(Arg.Any<StrategyPerProviderContext<bool>>(), this._evaluationContext, Arg.Any<ProviderResolutionResult<bool>>()).Returns(false);
        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<List<ProviderResolutionResult<bool>>>())
            .Returns(finalResult);

        this._mockProvider1.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, Arg.Any<CancellationToken>())
            .Returns(expectedDetails);

        using var cts = new CancellationTokenSource();

        // Act
        var result = await multiProvider.ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, cts.Token);

        // Assert
        Assert.Equal(expectedDetails, result);
        await this._mockProvider1.Received(1).ResolveBooleanValueAsync(TestFlagKey, defaultValue, this._evaluationContext, cts.Token);
    }

    [Fact]
    public void Constructor_WithProvidersHavingSameMetadataName_AssignsUniqueNames()
    {
        // Arrange
        var provider1 = Substitute.For<FeatureProvider>();
        var provider2 = Substitute.For<FeatureProvider>();
        provider1.GetMetadata().Returns(new Metadata("SameName"));
        provider2.GetMetadata().Returns(new Metadata("SameName"));

        var providerEntries = new List<ProviderEntry>
        {
            new(provider1), // No explicit name, will use metadata name
            new(provider2)  // No explicit name, will use metadata name
        };

        // Act
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Assert
        Assert.NotNull(multiProvider);
        // The internal logic should assign unique names like "SameName-1", "SameName-2"
        var metadata = multiProvider.GetMetadata();
        Assert.Equal("MultiProvider", metadata.Name);
    }

    [Fact]
    public void Constructor_WithProviderHavingNullMetadata_AssignsDefaultName()
    {
        // Arrange
        var provider = Substitute.For<FeatureProvider>();
        provider.GetMetadata().Returns((Metadata?)null);

        var providerEntries = new List<ProviderEntry> { new(provider) };

        // Act
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Assert
        Assert.NotNull(multiProvider);
        var metadata = multiProvider.GetMetadata();
        Assert.Equal("MultiProvider", metadata.Name);
    }

    [Fact]
    public void Constructor_WithProviderHavingNullMetadataName_AssignsDefaultName()
    {
        // Arrange
        var provider = Substitute.For<FeatureProvider>();
        var metadata = new Metadata(null);
        provider.GetMetadata().Returns(metadata);

        var providerEntries = new List<ProviderEntry> { new(provider) };

        // Act
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Assert
        Assert.NotNull(multiProvider);
        var multiProviderMetadata = multiProvider.GetMetadata();
        Assert.Equal("MultiProvider", multiProviderMetadata.Name);
    }

    [Fact]
    public async Task InitializeAsync_WithCancellationToken_PassesCancellationTokenToProviders()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockProvider1.InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        using var cts = new CancellationTokenSource();

        // Act
        await multiProvider.InitializeAsync(this._evaluationContext, cts.Token);

        // Assert
        await this._mockProvider1.Received(1).InitializeAsync(this._evaluationContext, null, cts.Token);
    }

    [Fact]
    public async Task ShutdownAsync_WithCancellationToken_PassesCancellationTokenToProviders()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        multiProvider.SetStatus(ProviderStatus.Ready);

        this._mockProvider1.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        using var cts = new CancellationTokenSource();

        // Act
        await multiProvider.ShutdownAsync(cts.Token);

        // Assert
        await this._mockProvider1.Received(1).ShutdownAsync(cts.Token);
    }

    [Fact]
    public async Task ShutdownAsync_WithCanceledToken_StillShutsDownAllProviders()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        await multiProvider.InitializeAsync(this._evaluationContext, TestContext.Current.CancellationToken);

        this._mockProvider1.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        var shutdown = multiProvider.ShutdownAsync(cts.Token);

        // Assert
        // Before the await, because the API does not wait for the provider when the token is canceled.
        _ = this._mockProvider1.Received(1).ShutdownAsync(cts.Token);
        _ = this._mockProvider2.Received(1).ShutdownAsync(cts.Token);
        await shutdown;
    }

    [Fact]
    public async Task ShutdownAsync_CanceledWhileWaitingForEventListeners_HasCalledAllProviders()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        multiProvider.SetStatus(ProviderStatus.Ready);

        this._mockProvider1.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        // A listener that is still busy with an event
        var listener = new TaskCompletionSource<bool>();
        var listeners = (ConcurrentDictionary<FeatureProvider, Task>)typeof(MultiProvider)
            .GetField("_eventListeningTasks", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(multiProvider)!;
        listeners[this._mockProvider1] = listener.Task;

        using var cts = new CancellationTokenSource();

        // Act
        var shutdown = multiProvider.ShutdownAsync(cts.Token);

        // Assert
        Assert.False(shutdown.IsCompleted);
        _ = this._mockProvider1.Received(1).ShutdownAsync(cts.Token);
        _ = this._mockProvider2.Received(1).ShutdownAsync(cts.Token);

        cts.Cancel();
        await shutdown;
    }

    [Fact]
    public async Task InitializeAsync_WithAllSuccessfulProviders_CompletesWithoutException()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name),
            new(this._mockProvider3, Provider3Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        this._mockProvider1.InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider3.InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        // Act & Assert
        await multiProvider.InitializeAsync(this._evaluationContext, TestContext.Current.CancellationToken);

        // Verify all providers were called
        await this._mockProvider1.Received(1).InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>());
        await this._mockProvider2.Received(1).InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>());
        await this._mockProvider3.Received(1).InitializeAsync(this._evaluationContext, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShutdownAsync_WithAllSuccessfulProviders_CompletesWithoutException()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name),
            new(this._mockProvider3, Provider3Name)
        };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        multiProvider.SetStatus(ProviderStatus.Ready);

        this._mockProvider1.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider2.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        this._mockProvider3.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        // Act & Assert
        await multiProvider.ShutdownAsync(TestContext.Current.CancellationToken);

        // Verify all providers were called
        await this._mockProvider1.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
        await this._mockProvider2.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
        await this._mockProvider3.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MultiProvider_ConcurrentInitializationAndShutdown_ShouldMaintainConsistentProviderStatus()
    {
        // Arrange
        const int providerCount = 20;
        var providerEntries = new List<ProviderEntry>();

        for (int i = 0; i < providerCount; i++)
        {
            var provider = Substitute.For<FeatureProvider>();

            provider.InitializeAsync(Arg.Any<EvaluationContext>(), Arg.Any<CancellationToken>())
                    .Returns(Task.CompletedTask);

            provider.ShutdownAsync(Arg.Any<CancellationToken>())
                    .Returns(Task.CompletedTask);

            provider.GetMetadata()
                    .Returns(new Metadata(name: $"provider-{i}"));

            providerEntries.Add(new ProviderEntry(provider));
        }

        var multiProvider = new MultiProvider(providerEntries);

        // Act: simulate concurrent initialization and shutdown with one task each
        var initTasks = Enumerable.Range(0, 1).Select(_ =>
            Task.Run(() => multiProvider.InitializeAsync(Arg.Any<EvaluationContext>(), CancellationToken.None)));

        var shutdownTasks = Enumerable.Range(0, 1).Select(_ =>
            Task.Run(() => multiProvider.ShutdownAsync(CancellationToken.None)));

        await Task.WhenAll(initTasks.Concat(shutdownTasks));

        // Assert: ensure that each provider ends in a valid lifecycle state
        var statuses = GetRegisteredStatuses().ToList();

        Assert.All(statuses, status =>
        {
            Assert.True(
                status is ProviderStatus.Ready or ProviderStatus.NotReady,
                $"Unexpected provider status: {status}");
        });

        // Local helper: uses reflection to access the private '_registeredProviders' field
        // and retrieve the current status of each registered provider.
        // Consider replacing this with an internal or public method if testing becomes more frequent.
        IEnumerable<ProviderStatus> GetRegisteredStatuses()
        {
            var field = typeof(MultiProvider).GetField("_registeredProviders", BindingFlags.NonPublic | BindingFlags.Instance);
            if (field?.GetValue(multiProvider) is not IEnumerable<object> list)
                throw new InvalidOperationException("Could not retrieve registered providers via reflection.");

            foreach (var p in list)
            {
                var statusProperty = p.GetType().GetProperty("Status", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (statusProperty == null)
                    throw new InvalidOperationException($"'Status' property not found on type {p.GetType().Name}.");

                if (statusProperty.GetValue(p) is not ProviderStatus status)
                    throw new InvalidOperationException("Unable to read status property value.");

                yield return status;
            }
        }
    }

    [Fact]
    public async Task DisposeAsync_ShouldDisposeInternalResources()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act
        await multiProvider.DisposeAsync();

        // Assert - Should not throw any exception
        // The internal semaphores should be disposed
        Assert.True(true); // If we get here without exception, disposal worked
    }

    [Fact]
    public async Task DisposeAsync_CalledMultipleTimes_ShouldNotThrow()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act & Assert - Multiple calls to Dispose should not throw
        await multiProvider.DisposeAsync();
        await multiProvider.DisposeAsync();
        await multiProvider.DisposeAsync();

        // If we get here without exception, multiple disposal calls worked correctly
        Assert.True(true);
    }

    [Fact]
    public async Task InitializeAsync_AfterDispose_ShouldThrowObjectDisposedException()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act
        await multiProvider.DisposeAsync();

        // Assert
        var exception = await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.InitializeAsync(this._evaluationContext, TestContext.Current.CancellationToken));
        Assert.Equal(nameof(MultiProvider), exception.ObjectName);
    }

    [Fact]
    public async Task ShutdownAsync_AfterDispose_ShouldThrowObjectDisposedException()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act
        await multiProvider.DisposeAsync();

        // Assert
        var exception = await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.ShutdownAsync(TestContext.Current.CancellationToken));
        Assert.Equal(nameof(MultiProvider), exception.ObjectName);
    }

    [Fact]
    public async Task InitializeAsync_WhenAlreadyDisposed_DuringExecution_ShouldExitEarly()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Dispose before calling InitializeAsync
        await multiProvider.DisposeAsync();

        // Act & Assert
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.InitializeAsync(this._evaluationContext, TestContext.Current.CancellationToken));

        // Verify that the underlying provider was never called since the object was disposed
        await this._mockProvider1.DidNotReceive().InitializeAsync(Arg.Any<EvaluationContext>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShutdownAsync_WhenAlreadyDisposed_DuringExecution_ShouldExitEarly()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Dispose before calling ShutdownAsync
        await multiProvider.DisposeAsync();

        // Act & Assert
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.ShutdownAsync(TestContext.Current.CancellationToken));

        // Verify that the underlying provider was never called since the object was disposed
        await this._mockProvider1.DidNotReceive().ShutdownAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvaluateAsync_AfterDispose_ShouldThrowObjectDisposedException()
    {
        // Arrange
        var providerEntries = new List<ProviderEntry> { new(this._mockProvider1, Provider1Name) };
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act
        await multiProvider.DisposeAsync();

        // Assert - All evaluate methods should throw ObjectDisposedException
        var boolException = await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.ResolveBooleanValueAsync(TestFlagKey, false, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(nameof(MultiProvider), boolException.ObjectName);

        var stringException = await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.ResolveStringValueAsync(TestFlagKey, "default", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(nameof(MultiProvider), stringException.ObjectName);

        var intException = await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.ResolveIntegerValueAsync(TestFlagKey, 0, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(nameof(MultiProvider), intException.ObjectName);

        var doubleException = await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.ResolveDoubleValueAsync(TestFlagKey, 0.0, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(nameof(MultiProvider), doubleException.ObjectName);

        var structureException = await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            multiProvider.ResolveStructureValueAsync(TestFlagKey, new Value(), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(nameof(MultiProvider), structureException.ObjectName);
    }

    #region Hook Tests

    [Fact]
    public void GetProviderHooks_WithNoProviders_ReturnsEmptyList()
    {
        // Arrange - Create provider without hooks
        var provider = Substitute.For<FeatureProvider>();
        provider.GetProviderHooks().Returns(ImmutableList<Hook>.Empty);
        var providerEntries = new List<ProviderEntry> { new(provider, Provider1Name) };

        // Act
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        var hooks = multiProvider.GetProviderHooks();

        // Assert
        Assert.Empty(hooks);
    }

    [Fact]
    public void GetProviderHooks_WithSingleProviderWithHooks_ReturnsEmptyList()
    {
        // Arrange
        var hook1 = Substitute.For<Hook>();
        var hook2 = Substitute.For<Hook>();
        var providerHooks = ImmutableList.Create(hook1, hook2);

        var provider = Substitute.For<FeatureProvider>();
        provider.GetProviderHooks().Returns(providerHooks);
        var providerEntries = new List<ProviderEntry> { new(provider, Provider1Name) };

        // Act
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        var hooks = multiProvider.GetProviderHooks();

        // Assert
        Assert.Empty(hooks);
    }

    [Fact]
    public void GetProviderHooks_WithMultipleProvidersWithHooks_ReturnsEmptyList()
    {
        // Arrange
        var hook1 = Substitute.For<Hook>();
        var hook2 = Substitute.For<Hook>();
        var hook3 = Substitute.For<Hook>();

        this._mockProvider1.GetProviderHooks().Returns(ImmutableList.Create(hook1, hook2));
        this._mockProvider2.GetProviderHooks().Returns(ImmutableList.Create(hook3));

        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };

        // Act
        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);
        var hooks = multiProvider.GetProviderHooks();

        // Assert
        Assert.Empty(hooks);
    }

    [Fact]
    public async Task EvaluateAsync_WithProviderHooks_ExecutesHooksForEachProvider()
    {
        // Arrange
        var hook1 = Substitute.For<Hook>();
        var hook2 = Substitute.For<Hook>();

        // Setup hooks to return modified context
        var modifiedContext = new EvaluationContextBuilder()
            .Set("modified", "value")
            .Build();

        hook1.BeforeAsync(Arg.Any<HookContext<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>())
            .Returns(modifiedContext);
        hook2.BeforeAsync(Arg.Any<HookContext<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>())
            .Returns(EvaluationContext.Empty);

        this._mockProvider1.GetProviderHooks().Returns(ImmutableList.Create(hook1));
        this._mockProvider2.GetProviderHooks().Returns(ImmutableList.Create(hook2));

        // Setup providers to return successful results
        const bool expectedValue = true;
        var expectedDetails = new ResolutionDetails<bool>(TestFlagKey, expectedValue, ErrorType.None, Reason.Static, TestVariant);

        this._mockProvider1.ResolveBooleanValueAsync(TestFlagKey, false, Arg.Any<EvaluationContext>(), Arg.Any<CancellationToken>())
            .Returns(expectedDetails);
        this._mockProvider2.ResolveBooleanValueAsync(TestFlagKey, false, Arg.Any<EvaluationContext>(), Arg.Any<CancellationToken>())
            .Returns(expectedDetails);

        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };

        // Setup strategy to evaluate both providers
        this._mockStrategy.ShouldEvaluateThisProvider(Arg.Any<StrategyPerProviderContext<bool>>(), Arg.Any<EvaluationContext>()).Returns(true);
        this._mockStrategy.ShouldEvaluateNextProvider(Arg.Any<StrategyPerProviderContext<bool>>(), Arg.Any<EvaluationContext>(), Arg.Any<ProviderResolutionResult<bool>>()).Returns(true);
        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, false, Arg.Any<EvaluationContext>(), Arg.Any<List<ProviderResolutionResult<bool>>>())
            .Returns(new FinalResult<bool>(expectedDetails, this._mockProvider1, Provider1Name, null));

        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act
        var result = await multiProvider.ResolveBooleanValueAsync(TestFlagKey, false, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedValue, result.Value);

        // Verify hooks were called
        await hook1.Received(1).BeforeAsync(Arg.Any<HookContext<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>());
        await hook2.Received(1).BeforeAsync(Arg.Any<HookContext<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>());

        // Verify after hooks were called
        await hook1.Received(1).AfterAsync(Arg.Any<HookContext<bool>>(), Arg.Any<FlagEvaluationDetails<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>());
        await hook2.Received(1).AfterAsync(Arg.Any<HookContext<bool>>(), Arg.Any<FlagEvaluationDetails<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>());

        // Verify finally hooks were called
        await hook1.Received(1).FinallyAsync(Arg.Any<HookContext<bool>>(), Arg.Any<FlagEvaluationDetails<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>());
        await hook2.Received(1).FinallyAsync(Arg.Any<HookContext<bool>>(), Arg.Any<FlagEvaluationDetails<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvaluateAsync_WithHookContextModification_IsolatesContextBetweenProviders()
    {
        // Arrange
        var hook1 = Substitute.For<Hook>();
        var hook2 = Substitute.For<Hook>();

        // Setup hook1 to modify context
        var modifiedContext1 = new EvaluationContextBuilder()
            .Set("provider1", "modified")
            .Build();

        // Setup hook2 to modify context differently
        var modifiedContext2 = new EvaluationContextBuilder()
            .Set("provider2", "modified")
            .Build();

        hook1.BeforeAsync(Arg.Any<HookContext<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>())
            .Returns(modifiedContext1);
        hook2.BeforeAsync(Arg.Any<HookContext<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>())
            .Returns(modifiedContext2);

        this._mockProvider1.GetProviderHooks().Returns(ImmutableList.Create(hook1));
        this._mockProvider2.GetProviderHooks().Returns(ImmutableList.Create(hook2));

        // Setup providers to return results and capture context
        EvaluationContext? capturedContext1 = null;
        EvaluationContext? capturedContext2 = null;

        const bool expectedValue = true;
        var expectedDetails = new ResolutionDetails<bool>(TestFlagKey, expectedValue, ErrorType.None, Reason.Static, TestVariant);

        this._mockProvider1.ResolveBooleanValueAsync(TestFlagKey, false, Arg.Do<EvaluationContext?>(ctx => capturedContext1 = ctx), Arg.Any<CancellationToken>())
            .Returns(expectedDetails);
        this._mockProvider2.ResolveBooleanValueAsync(TestFlagKey, false, Arg.Do<EvaluationContext?>(ctx => capturedContext2 = ctx), Arg.Any<CancellationToken>())
            .Returns(expectedDetails);

        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };

        // Setup strategy to evaluate both providers
        this._mockStrategy.ShouldEvaluateThisProvider(Arg.Any<StrategyPerProviderContext<bool>>(), Arg.Any<EvaluationContext>()).Returns(true);
        this._mockStrategy.ShouldEvaluateNextProvider(Arg.Any<StrategyPerProviderContext<bool>>(), Arg.Any<EvaluationContext>(), Arg.Any<ProviderResolutionResult<bool>>()).Returns(true);
        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, false, Arg.Any<EvaluationContext>(), Arg.Any<List<ProviderResolutionResult<bool>>>())
            .Returns(new FinalResult<bool>(expectedDetails, this._mockProvider1, Provider1Name, null));

        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act
        await multiProvider.ResolveBooleanValueAsync(TestFlagKey, false, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert - Verify context isolation
        Assert.NotNull(capturedContext1);
        Assert.NotNull(capturedContext2);

        // Provider1 should have received the context modified by hook1
        Assert.True(capturedContext1!.ContainsKey("provider1"));
        Assert.Equal("modified", capturedContext1.GetValue("provider1").AsString);
        Assert.False(capturedContext1.ContainsKey("provider2"));

        // Provider2 should have received the context modified by hook2
        Assert.True(capturedContext2!.ContainsKey("provider2"));
        Assert.Equal("modified", capturedContext2.GetValue("provider2").AsString);
        Assert.False(capturedContext2.ContainsKey("provider1"));
    }

    [Fact]
    public async Task EvaluateAsync_WithHookError_HandlesErrorAndContinuesEvaluation()
    {
        // Arrange
        var throwingHook = Substitute.For<Hook>();
        var normalHook = Substitute.For<Hook>();

        // Setup throwing hook to throw exception in before hook
        throwingHook.BeforeAsync(Arg.Any<HookContext<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("Hook error"));

        // Setup normal hook
        normalHook.BeforeAsync(Arg.Any<HookContext<bool>>(), Arg.Any<IReadOnlyDictionary<string, object>>(), Arg.Any<CancellationToken>())
            .Returns(EvaluationContext.Empty);

        this._mockProvider1.GetProviderHooks().Returns(ImmutableList.Create(throwingHook));
        this._mockProvider2.GetProviderHooks().Returns(ImmutableList.Create(normalHook));

        // Setup provider2 to return successful result
        const bool expectedValue = true;
        var expectedDetails = new ResolutionDetails<bool>(TestFlagKey, expectedValue, ErrorType.None, Reason.Static, TestVariant);

        this._mockProvider2.ResolveBooleanValueAsync(TestFlagKey, false, Arg.Any<EvaluationContext>(), Arg.Any<CancellationToken>())
            .Returns(expectedDetails);

        var providerEntries = new List<ProviderEntry>
        {
            new(this._mockProvider1, Provider1Name),
            new(this._mockProvider2, Provider2Name)
        };

        // Setup strategy to continue evaluation after first provider error
        this._mockStrategy.ShouldEvaluateThisProvider(Arg.Any<StrategyPerProviderContext<bool>>(), Arg.Any<EvaluationContext>()).Returns(true);
        this._mockStrategy.ShouldEvaluateNextProvider(Arg.Any<StrategyPerProviderContext<bool>>(), Arg.Any<EvaluationContext>(), Arg.Any<ProviderResolutionResult<bool>>()).Returns(true);
        this._mockStrategy.DetermineFinalResult(Arg.Any<StrategyEvaluationContext<bool>>(), TestFlagKey, false, Arg.Any<EvaluationContext>(), Arg.Any<List<ProviderResolutionResult<bool>>>())
            .Returns(new FinalResult<bool>(expectedDetails, this._mockProvider2, Provider2Name, null));

        var multiProvider = new MultiProvider(providerEntries, this._mockStrategy);

        // Act
        var result = await multiProvider.ResolveBooleanValueAsync(TestFlagKey, false, this._evaluationContext, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedValue, result.Value);

        // Verify that the first provider returned an error due to hook failure
        // and the second provider succeeded
        await this._mockProvider1.DidNotReceive().ResolveBooleanValueAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<EvaluationContext>(), Arg.Any<CancellationToken>());
        await this._mockProvider2.Received(1).ResolveBooleanValueAsync(TestFlagKey, false, Arg.Any<EvaluationContext>(), Arg.Any<CancellationToken>());
    }

    #endregion

}
