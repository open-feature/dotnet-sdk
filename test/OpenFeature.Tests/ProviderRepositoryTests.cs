using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using OpenFeature.Constant;
using OpenFeature.Model;

// We intentionally do not await for purposes of validating behavior.
#pragma warning disable CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed

namespace OpenFeature.Tests;

public class ProviderRepositoryTests
{
    [Fact]
    public async Task Default_Provider_Is_Set_Without_Await()
    {
        var repository = new ProviderRepository();
        var provider = new NoOpFeatureProvider();
        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync(provider, context, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(provider, repository.GetProvider());
    }

    [Fact]
    public async Task Initialization_Provider_Method_Is_Invoked_For_Setting_Default_Provider()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);
        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync(providerMock, context, cancellationToken: TestContext.Current.CancellationToken);
        providerMock.Received(1).InitializeAsync(context, null, TestContext.Current.CancellationToken);
        providerMock.DidNotReceive().ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AfterInitialization_Is_Invoked_For_Setting_Default_Provider()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);
        var context = new EvaluationContextBuilder().Build();
        var callCount = 0;
        await repository.SetProviderAsync(providerMock, context, afterInitSuccess: (theProvider, ct) =>
        {
            Assert.Equal(providerMock, theProvider);
            callCount++;
            return Task.CompletedTask;
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task AfterInitialization_Is_Invoked_With_CancellationToken()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);

        using var cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = cancellationTokenSource.Token;

        var context = new EvaluationContextBuilder().Build();

        var initCancellationToken = CancellationToken.None;
        await repository.SetProviderAsync(providerMock, context, afterInitSuccess: (theProvider, ct) =>
        {
            Assert.Equal(providerMock, theProvider);

            initCancellationToken = ct;

            return Task.CompletedTask;
        }, cancellationToken: cancellationToken);

        Assert.Equal(cancellationToken, initCancellationToken);
    }

    [Fact]
    public async Task AfterError_Is_Invoked_If_Initialization_Errors_Default_Provider()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);
        var context = new EvaluationContextBuilder().Build();
        providerMock.When(x => x.InitializeAsync(context, null, Arg.Any<CancellationToken>())).Throw(new Exception("BAD THINGS"));
        var callCount = 0;
        Exception? receivedError = null;
        await repository.SetProviderAsync(providerMock, context, afterInitError: (theProvider, error, ct) =>
        {
            Assert.Equal(providerMock, theProvider);
            callCount++;
            receivedError = error;
            return Task.CompletedTask;
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("BAD THINGS", receivedError?.Message);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task AfterError_Is_Invoked_With_CancellationToken()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);

        using var cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = cancellationTokenSource.Token;

        var context = new EvaluationContextBuilder().Build();
        providerMock.When(x => x.InitializeAsync(context, null, cancellationToken)).Throw(new Exception("BAD THINGS"));

        var errorCancellationToken = CancellationToken.None;
        await repository.SetProviderAsync(providerMock, context, afterInitError: (theProvider, error, ct) =>
        {
            Assert.Equal(providerMock, theProvider);

            errorCancellationToken = ct;

            return Task.CompletedTask;
        }, cancellationToken: cancellationToken);

        Assert.Equal(cancellationToken, errorCancellationToken);
    }

    [Theory]
    [InlineData(ProviderStatus.Ready)]
    [InlineData(ProviderStatus.Stale)]
    [InlineData(ProviderStatus.Error)]
    internal async Task Initialize_Is_Not_Called_For_Ready_Provider(ProviderStatus status)
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(status);
        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync(providerMock, context, cancellationToken: TestContext.Current.CancellationToken);
        providerMock.DidNotReceive().InitializeAsync(context, null, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(ProviderStatus.Ready)]
    [InlineData(ProviderStatus.Stale)]
    [InlineData(ProviderStatus.Error)]
    internal async Task AfterInitialize_Is_Not_Called_For_Ready_Provider(ProviderStatus status)
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(status);
        var context = new EvaluationContextBuilder().Build();
        var callCount = 0;
        await repository.SetProviderAsync(providerMock, context, afterInitSuccess: (provider, ct) =>
        {
            callCount++;
            return Task.CompletedTask;
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, callCount);
    }

    [Fact]
    public async Task Replaced_Default_Provider_Is_Shutdown()
    {
        var repository = new ProviderRepository();
        var provider1 = Substitute.For<FeatureProvider>();
        provider1.Status.Returns(ProviderStatus.NotReady);

        var provider2 = Substitute.For<FeatureProvider>();
        provider2.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync(provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync(provider2, context, cancellationToken: TestContext.Current.CancellationToken);
        provider1.Received(1).ShutdownAsync(TestContext.Current.CancellationToken);
        provider2.DidNotReceive().ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Named_Provider_Provider_Is_Set_Without_Await()
    {
        var repository = new ProviderRepository();
        var provider = new NoOpFeatureProvider();
        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync("the-name", provider, context, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(provider, repository.GetProvider("the-name"));
    }

    [Fact]
    public async Task Initialization_Provider_Method_Is_Invoked_For_Setting_Named_Provider()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);
        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync("the-name", providerMock, context, cancellationToken: TestContext.Current.CancellationToken);
        providerMock.Received(1).InitializeAsync(context, "the-name", TestContext.Current.CancellationToken);
        providerMock.DidNotReceive().ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AfterInitialization_Is_Invoked_For_Setting_Named_Provider()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);
        var context = new EvaluationContextBuilder().Build();
        var callCount = 0;
        await repository.SetProviderAsync("the-name", providerMock, context, afterInitSuccess: (theProvider, ct) =>
        {
            Assert.Equal(providerMock, theProvider);
            callCount++;
            return Task.CompletedTask;
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task AfterInitialization_WithNamedProvider_Is_Invoked_With_CancellationToken()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();
        using var cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = cancellationTokenSource.Token;

        var initCancellationToken = CancellationToken.None;
        await repository.SetProviderAsync("the-name", providerMock, context, afterInitSuccess: (theProvider, ct) =>
        {
            Assert.Equal(providerMock, theProvider);

            initCancellationToken = ct;

            return Task.CompletedTask;
        }, cancellationToken: cancellationToken);

        Assert.Equal(cancellationToken, initCancellationToken);
    }

    [Fact]
    public async Task AfterError_Is_Invoked_If_Initialization_Errors_Named_Provider()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);
        var context = new EvaluationContextBuilder().Build();
        providerMock.When(x => x.InitializeAsync(context, "the-provider", Arg.Any<CancellationToken>())).Throw(new Exception("BAD THINGS"));
        var callCount = 0;
        Exception? receivedError = null;
        await repository.SetProviderAsync("the-provider", providerMock, context, afterInitError: (theProvider, error, ct) =>
        {
            Assert.Equal(providerMock, theProvider);
            callCount++;
            receivedError = error;
            return Task.CompletedTask;
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("BAD THINGS", receivedError?.Message);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task AfterError_WithNamedProvider_Is_Invoked_With_CancellationToken()
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(ProviderStatus.NotReady);

        using var cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = cancellationTokenSource.Token;

        var context = new EvaluationContextBuilder().Build();
        providerMock.When(x => x.InitializeAsync(context, "the-provider", cancellationToken)).Throw(new Exception("BAD THINGS"));

        var errorCancellationToken = CancellationToken.None;
        await repository.SetProviderAsync("the-provider", providerMock, context, afterInitError: (theProvider, error, ct) =>
        {
            Assert.Equal(providerMock, theProvider);

            errorCancellationToken = ct;

            return Task.CompletedTask;
        }, cancellationToken: cancellationToken);

        Assert.Equal(cancellationToken, errorCancellationToken);
    }

    [Theory]
    [InlineData(ProviderStatus.Ready)]
    [InlineData(ProviderStatus.Stale)]
    [InlineData(ProviderStatus.Error)]
    internal async Task Initialize_Is_Not_Called_For_Ready_Named_Provider(ProviderStatus status)
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(status);
        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync("the-name", providerMock, context, cancellationToken: TestContext.Current.CancellationToken);
        providerMock.DidNotReceive().InitializeAsync(context, "the-name", TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(ProviderStatus.Ready)]
    [InlineData(ProviderStatus.Stale)]
    [InlineData(ProviderStatus.Error)]
    internal async Task AfterInitialize_Is_Not_Called_For_Ready_Named_Provider(ProviderStatus status)
    {
        var repository = new ProviderRepository();
        var providerMock = Substitute.For<FeatureProvider>();
        providerMock.Status.Returns(status);
        var context = new EvaluationContextBuilder().Build();
        var callCount = 0;
        await repository.SetProviderAsync("the-name", providerMock, context, afterInitSuccess: (provider, ct) =>
            {
                callCount++;
                return Task.CompletedTask;
            }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, callCount);
    }

    [Fact]
    public async Task Replaced_Named_Provider_Is_Shutdown()
    {
        var repository = new ProviderRepository();
        var provider1 = Substitute.For<FeatureProvider>();
        provider1.Status.Returns(ProviderStatus.NotReady);

        var provider2 = Substitute.For<FeatureProvider>();
        provider2.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync("the-name", provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("the-name", provider2, context, cancellationToken: TestContext.Current.CancellationToken);
        provider1.Received(1).ShutdownAsync(TestContext.Current.CancellationToken);
        provider2.DidNotReceive().ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task In_Use_Provider_Named_And_Default_Is_Not_Shutdown()
    {
        var repository = new ProviderRepository();
        var provider1 = Substitute.For<FeatureProvider>();
        provider1.Status.Returns(ProviderStatus.NotReady);

        var provider2 = Substitute.For<FeatureProvider>();
        provider2.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync(provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("A", provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        // Provider one is replaced for "A", but not default.
        await repository.SetProviderAsync("A", provider2, context, cancellationToken: TestContext.Current.CancellationToken);

        provider1.DidNotReceive().ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task In_Use_Provider_Two_Named_Is_Not_Shutdown()
    {
        var repository = new ProviderRepository();
        var provider1 = Substitute.For<FeatureProvider>();
        provider1.Status.Returns(ProviderStatus.NotReady);

        var provider2 = Substitute.For<FeatureProvider>();
        provider2.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync("B", provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("A", provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        // Provider one is replaced for "A", but not "B".
        await repository.SetProviderAsync("A", provider2, context, cancellationToken: TestContext.Current.CancellationToken);

        provider1.DidNotReceive().ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task When_All_Instances_Are_Removed_Shutdown_Is_Called()
    {
        var repository = new ProviderRepository();
        var provider1 = Substitute.For<FeatureProvider>();
        provider1.Status.Returns(ProviderStatus.NotReady);

        var provider2 = Substitute.For<FeatureProvider>();
        provider2.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync("B", provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("A", provider1, context, cancellationToken: TestContext.Current.CancellationToken);

        await repository.SetProviderAsync("A", provider2, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("B", provider2, context, cancellationToken: TestContext.Current.CancellationToken);

        provider1.Received(1).ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Can_Get_Providers_By_Name()
    {
        var repository = new ProviderRepository();
        var provider1 = Substitute.For<FeatureProvider>();
        provider1.Status.Returns(ProviderStatus.NotReady);

        var provider2 = Substitute.For<FeatureProvider>();
        provider2.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync("A", provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("B", provider2, context, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(provider1, repository.GetProvider("A"));
        Assert.Equal(provider2, repository.GetProvider("B"));
    }

    [Fact]
    public async Task Replaced_Named_Provider_Gets_Latest_Set()
    {
        var repository = new ProviderRepository();
        var provider1 = Substitute.For<FeatureProvider>();
        provider1.Status.Returns(ProviderStatus.NotReady);

        var provider2 = Substitute.For<FeatureProvider>();
        provider2.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync("A", provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("A", provider2, context, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(provider2, repository.GetProvider("A"));
    }

    [Fact]
    public async Task Can_Shutdown_All_Providers()
    {
        var repository = new ProviderRepository();
        var provider1 = Substitute.For<FeatureProvider>();
        provider1.Status.Returns(ProviderStatus.NotReady);

        var provider2 = Substitute.For<FeatureProvider>();
        provider2.Status.Returns(ProviderStatus.NotReady);

        var provider3 = Substitute.For<FeatureProvider>();
        provider3.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync(provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("provider1", provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("provider2", provider2, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("provider2a", provider2, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("provider3", provider3, context, cancellationToken: TestContext.Current.CancellationToken);

        await repository.ShutdownAsync(cancellationToken: TestContext.Current.CancellationToken);

        provider1.Received(1).ShutdownAsync(TestContext.Current.CancellationToken);
        provider2.Received(1).ShutdownAsync(TestContext.Current.CancellationToken);
        provider3.Received(1).ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Shutdown_Calls_Every_Provider_When_Providers_Do_Not_Finish()
    {
        var repository = new ProviderRepository();
        var releaseShutdown = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var provider1 = CreateProviderWithShutdown("provider1", releaseShutdown.Task);
        var provider2 = CreateProviderWithShutdown("provider2", releaseShutdown.Task);
        var provider3 = CreateProviderWithShutdown("provider3", releaseShutdown.Task);

        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync(provider1, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("A", provider2, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("B", provider3, context, cancellationToken: TestContext.Current.CancellationToken);

        var shutdown = repository.ShutdownAsync(cancellationToken: CancellationToken.None);

        _ = provider1.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
        _ = provider2.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
        _ = provider3.Received(1).ShutdownAsync(Arg.Any<CancellationToken>());
        Assert.False(shutdown.IsCompleted);

        releaseShutdown.TrySetResult(true);
        await Utils.WaitOrTimeoutAsync(shutdown, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Canceled_Shutdown_Logs_Providers_That_Fail_Or_Do_Not_Finish()
    {
        var logger = new FakeLogger();
        var repository = new ProviderRepository();
        repository.SetLogger(logger);

        var hanging = CreateProviderWithShutdown("hanging", Task.Delay(Timeout.Infinite, CancellationToken.None));
        var finished = CreateProviderWithShutdown("finished", Task.CompletedTask);
        var faulted = CreateProviderWithShutdown("faulted", Task.FromException(new InvalidOperationException("faulted")));
        var throwing = CreateProviderWithShutdown("throwing", Task.CompletedTask);
        throwing.ShutdownAsync(Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("throwing"));

        var context = new EvaluationContextBuilder().Build();

        await repository.SetProviderAsync(hanging, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("A", finished, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("B", faulted, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("C", throwing, context, cancellationToken: TestContext.Current.CancellationToken);

        using var cancellationTokenSource = new CancellationTokenSource();
        var shutdown = repository.ShutdownAsync(cancellationToken: cancellationTokenSource.Token);
        Assert.False(shutdown.IsCompleted);

        cancellationTokenSource.Cancel();
        await Utils.WaitOrTimeoutAsync(shutdown, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));

        var records = logger.Collector.GetSnapshot();
        Assert.Equal(3, records.Count);
        Assert.All(records, record =>
        {
            Assert.Equal(105, record.Id);
            Assert.Equal(LogLevel.Error, record.Level);
        });
        Assert.IsAssignableFrom<OperationCanceledException>(Assert.Single(records, record => record.Message.Contains("hanging")).Exception);
        Assert.IsType<InvalidOperationException>(Assert.Single(records, record => record.Message.Contains("faulted")).Exception);
        Assert.IsType<InvalidOperationException>(Assert.Single(records, record => record.Message.Contains("throwing")).Exception);
    }

    [Fact]
    public async Task Setting_Same_Default_Provider_Has_No_Effect()
    {
        var repository = new ProviderRepository();
        var provider = Substitute.For<FeatureProvider>();
        provider.Status.Returns(ProviderStatus.NotReady);
        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync(provider, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync(provider, context, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(provider, repository.GetProvider());
        provider.Received(1).InitializeAsync(context, null, TestContext.Current.CancellationToken);
        provider.DidNotReceive().ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Setting_Null_Default_Provider_Has_No_Effect()
    {
        var repository = new ProviderRepository();
        var provider = Substitute.For<FeatureProvider>();
        provider.Status.Returns(ProviderStatus.NotReady);
        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync(provider, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync(null, context, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(provider, repository.GetProvider());
        provider.Received(1).InitializeAsync(context, null, TestContext.Current.CancellationToken);
        provider.DidNotReceive().ShutdownAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Setting_Null_Named_Provider_Removes_It()
    {
        var repository = new ProviderRepository();

        var namedProvider = Substitute.For<FeatureProvider>();
        namedProvider.Status.Returns(ProviderStatus.NotReady);

        var defaultProvider = Substitute.For<FeatureProvider>();
        defaultProvider.Status.Returns(ProviderStatus.NotReady);

        var context = new EvaluationContextBuilder().Build();
        await repository.SetProviderAsync(defaultProvider, context, cancellationToken: TestContext.Current.CancellationToken);

        await repository.SetProviderAsync("named-provider", namedProvider, context, cancellationToken: TestContext.Current.CancellationToken);
        await repository.SetProviderAsync("named-provider", null, context, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(defaultProvider, repository.GetProvider("named-provider"));
    }

    private static FeatureProvider CreateProviderWithShutdown(string name, Task shutdown)
    {
        var provider = Substitute.For<FeatureProvider>();
        provider.Status.Returns(ProviderStatus.NotReady);
        provider.GetMetadata().Returns(new Metadata(name));
        provider.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(shutdown);
        return provider;
    }
}
