using AutoFixture;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using OpenFeature.Constant;
using OpenFeature.Model;
using OpenFeature.Tests.Internal;

namespace OpenFeature.Tests;

public class OpenFeatureEventTest : ClearOpenFeatureInstanceFixture
{
    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    public async Task Event_Executor_Should_Propagate_Events_ToGlobal_Handler()
    {
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        var eventExecutor = new EventExecutor();

        eventExecutor.AddApiLevelHandler(ProviderEventTypes.ProviderConfigurationChanged, eventHandler);

        var eventMetadata = new ImmutableMetadata(new Dictionary<string, object> { { "foo", "bar" } });
        var myEvent = new Event
        {
            EventPayload = new ProviderEventPayload
            {
                Type = ProviderEventTypes.ProviderConfigurationChanged,
                Message = "The provider is ready",
                EventMetadata = eventMetadata,
                FlagsChanged = new List<string>
                {
                    "flag1", "flag2"
                }
            }
        };
        eventExecutor.EventChannel.Writer.TryWrite(myEvent);

        Thread.Sleep(1000);

        eventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload == myEvent.EventPayload));

        // shut down the event executor
        await eventExecutor.ShutdownAsync(TestContext.Current.CancellationToken);

        // the next event should not be propagated to the event handler
        var newEventPayload = new ProviderEventPayload
        {
            Type = ProviderEventTypes.ProviderStale
        };

        eventExecutor.EventChannel.Writer.TryWrite(newEventPayload);

        eventHandler.DidNotReceive().Invoke(newEventPayload);

        eventHandler.DidNotReceive().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.Type == ProviderEventTypes.ProviderStale));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.2", "The `API` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    public async Task API_Level_Event_Handlers_Should_Be_Registered()
    {
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        Api.Instance.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);
        Api.Instance.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, eventHandler);
        Api.Instance.AddHandler(ProviderEventTypes.ProviderError, eventHandler);
        Api.Instance.AddHandler(ProviderEventTypes.ProviderStale, eventHandler);

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        await testProvider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);
        await testProvider.SendEventAsync(ProviderEventTypes.ProviderError, TestContext.Current.CancellationToken);
        await testProvider.SendEventAsync(ProviderEventTypes.ProviderStale, TestContext.Current.CancellationToken);

        await Utils.AssertUntilAsync(_ => eventHandler
            .Received()
            .Invoke(
                Arg.Is<ProviderEventPayload>(
                    payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderReady
                )));

        await Utils.AssertUntilAsync(_ => eventHandler
            .Received()
            .Invoke(
                Arg.Is<ProviderEventPayload>(
                    payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderConfigurationChanged
                )));

        await Utils.AssertUntilAsync(_ => eventHandler
            .Received()
            .Invoke(
                Arg.Is<ProviderEventPayload>(
                    payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderError
                )));

        await Utils.AssertUntilAsync(_ => eventHandler
            .Received()
            .Invoke(
                Arg.Is<ProviderEventPayload>(
                    payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderStale
                )));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.2", "The `API` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.3.1", "If the provider's `initialize` function terminates normally, `PROVIDER_READY` handlers MUST run.")]
    [Specification("5.3.3", "Handlers attached after the provider is already in the associated state, MUST run immediately.")]
    public async Task API_Level_Event_Handlers_Should_Be_Informed_About_Ready_State_After_Registering_Provider_Ready()
    {
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        Api.Instance.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);

        await Utils.AssertUntilAsync(_ => eventHandler
            .Received()
            .Invoke(
                Arg.Is<ProviderEventPayload>(
                    payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderReady
                )));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.2", "The `API` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.3.1", "If the provider's `initialize` function terminates normally, `PROVIDER_READY` handlers MUST run.")]
    [Specification("5.3.3", "Handlers attached after the provider is already in the associated state, MUST run immediately.")]
    public async Task API_Level_Event_Handlers_Should_Be_Informed_About_Ready_State_After_Registering_Provider_Ready_Sync()
    {
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        Api.Instance.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);

        await Utils.AssertUntilAsync(_ => eventHandler
            .Received()
            .Invoke(
                Arg.Is<ProviderEventPayload>(
                    payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderReady
                )));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.2", "The `API` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.3.2", "If the provider's `initialize` function terminates abnormally, `PROVIDER_ERROR` handlers MUST run.")]
    [Specification("5.3.3", "Handlers attached after the provider is already in the associated state, MUST run immediately.")]
    public async Task API_Level_Event_Handlers_Should_Be_Informed_About_Error_State_After_Registering_Provider_Error()
    {
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        testProvider.Status = ProviderStatus.Error;

        Api.Instance.AddHandler(ProviderEventTypes.ProviderError, eventHandler);

        await Utils.AssertUntilAsync(_ => eventHandler
            .Received()
            .Invoke(
                Arg.Is<ProviderEventPayload>(
                    payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderError
                )));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.2", "The `API` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.3.3", "Handlers attached after the provider is already in the associated state, MUST run immediately.")]
    public async Task API_Level_Event_Handlers_Should_Be_Informed_About_Stale_State_After_Registering_Provider_Stale()
    {
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        testProvider.Status = ProviderStatus.Stale;

        Api.Instance.AddHandler(ProviderEventTypes.ProviderStale, eventHandler);

        await Utils.AssertUntilAsync(_ => eventHandler
            .Received()
            .Invoke(
                Arg.Is<ProviderEventPayload>(
                    payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderStale
                )));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.2", "The `API` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.2.6", "Event handlers MUST persist across `provider` changes.")]
    public async Task API_Level_Event_Handlers_Should_Be_Exchangeable()
    {
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        Api.Instance.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);
        Api.Instance.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, eventHandler);

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        await testProvider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        var newTestProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(newTestProvider, TestContext.Current.CancellationToken);

        await newTestProvider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.AssertUntilAsync(
            _ => eventHandler.Received(2).Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderReady))
        );
        await Utils.AssertUntilAsync(
            _ => eventHandler.Received(2).Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderConfigurationChanged))
        );
    }

    [Fact]
    [Specification("5.2.2", "The `API` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.2.7", "The `API` and `client` MUST provide a function allowing the removal of event handlers.")]
    public async Task API_Level_Event_Handlers_Should_Be_Removable()
    {
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        Api.Instance.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        Thread.Sleep(1000);
        Api.Instance.RemoveHandler(ProviderEventTypes.ProviderReady, eventHandler);

        var newTestProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(newTestProvider, TestContext.Current.CancellationToken);

        eventHandler.Received(1).Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.2.5", "If a `handler function` terminates abnormally, other `handler` functions MUST run.")]
    public async Task API_Level_Event_Handlers_Should_Be_Executed_When_Other_Handler_Fails()
    {
        var fixture = new Fixture();

        var failingEventHandler = Substitute.For<EventHandlerDelegate>();
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        failingEventHandler.When(x => x.Invoke(Arg.Any<ProviderEventPayload>()))
            .Do(x => throw new Exception());

        Api.Instance.AddHandler(ProviderEventTypes.ProviderReady, failingEventHandler);
        Api.Instance.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);

        var testProvider = new TestProvider(fixture.Create<string>());
        await Api.Instance.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        await Utils.AssertUntilAsync(
            _ => failingEventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name))
        );
        await Utils.AssertUntilAsync(
            _ => eventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name))
        );
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    public async Task Client_Level_Event_Handlers_Should_Be_Registered()
    {
        var fixture = new Fixture();
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        var domain = fixture.Create<string>();
        var clientVersion = fixture.Create<string>();
        var myClient = Api.Instance.GetClient(domain, clientVersion);

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(myClient.GetMetadata().Name!, testProvider, TestContext.Current.CancellationToken);

        myClient.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);

        eventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.2.5", "If a `handler function` terminates abnormally, other `handler` functions MUST run.")]
    public async Task Client_Level_Event_Handlers_Should_Be_Executed_When_Other_Handler_Fails()
    {
        var fixture = new Fixture();

        var failingEventHandler = Substitute.For<EventHandlerDelegate>();
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        failingEventHandler.When(x => x.Invoke(Arg.Any<ProviderEventPayload>()))
            .Do(x => throw new Exception());

        var domain = fixture.Create<string>();
        var clientVersion = fixture.Create<string>();
        var myClient = Api.Instance.GetClient(domain, clientVersion);

        myClient.AddHandler(ProviderEventTypes.ProviderReady, failingEventHandler);
        myClient.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(myClient.GetMetadata().Name!, testProvider, TestContext.Current.CancellationToken);

        await Utils.AssertUntilAsync(
            _ => failingEventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name))
        );
        await Utils.AssertUntilAsync(
            _ => eventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name))
        );
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.1.3", "When a `provider` signals the occurrence of a particular `event`, event handlers on clients which are not associated with that provider MUST NOT run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    public async Task Client_Level_Event_Handlers_Should_Be_Registered_To_Default_Provider()
    {
        var fixture = new Fixture();
        var eventHandler = Substitute.For<EventHandlerDelegate>();
        var clientEventHandler = Substitute.For<EventHandlerDelegate>();

        var myClientWithNoBoundProvider = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());
        var myClientWithBoundProvider = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());

        var apiProvider = new TestProvider(fixture.Create<string>());
        var clientProvider = new TestProvider(fixture.Create<string>());

        // set the default provider on API level, but not specifically to the client
        await Api.Instance.SetProviderAsync(apiProvider, TestContext.Current.CancellationToken);
        // set the other provider specifically for the client
        await Api.Instance.SetProviderAsync(myClientWithBoundProvider.GetMetadata().Name!, clientProvider, TestContext.Current.CancellationToken);

        myClientWithNoBoundProvider.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);
        myClientWithBoundProvider.AddHandler(ProviderEventTypes.ProviderReady, clientEventHandler);

        eventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == apiProvider.GetMetadata().Name));
        eventHandler.DidNotReceive().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == clientProvider.GetMetadata().Name));

        clientEventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == clientProvider.GetMetadata().Name));
        clientEventHandler.DidNotReceive().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == apiProvider.GetMetadata().Name));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.1.3", "When a `provider` signals the occurrence of a particular `event`, event handlers on clients which are not associated with that provider MUST NOT run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.2.6", "Event handlers MUST persist across `provider` changes.")]
    public async Task Client_Level_Event_Handlers_Should_Be_Receive_Events_From_Named_Provider_Instead_of_Default()
    {
        var fixture = new Fixture();
        var clientEventHandler = Substitute.For<EventHandlerDelegate>();

        var client = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());

        var defaultProvider = new TestProvider(fixture.Create<string>());
        var clientProvider = new TestProvider(fixture.Create<string>());

        // set the default provider
        await Api.Instance.SetProviderAsync(defaultProvider, TestContext.Current.CancellationToken);

        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, clientEventHandler);

        await defaultProvider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        // verify that the client received the event from the default provider as there is no named provider registered yet
        await Utils.AssertUntilAsync(
            _ => clientEventHandler.Received(1)
                .Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == defaultProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderConfigurationChanged))
        );

        // set the other provider specifically for the client
        await Api.Instance.SetProviderAsync(client.GetMetadata().Name!, clientProvider, TestContext.Current.CancellationToken);

        // now, send another event for the default handler
        await defaultProvider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);
        await clientProvider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        // now the client should have received only the event from the named provider
        await Utils.AssertUntilAsync(
            _ => clientEventHandler.Received(1).Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == clientProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderConfigurationChanged))
        );
        // for the default provider, the number of received events should stay unchanged
        await Utils.AssertUntilAsync(
            _ => clientEventHandler.Received(1)
                .Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == defaultProvider.GetMetadata().Name && payload.Type == ProviderEventTypes.ProviderConfigurationChanged))
        );
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.3.1", "If the provider's `initialize` function terminates normally, `PROVIDER_READY` handlers MUST run.")]
    [Specification("5.3.3", "Handlers attached after the provider is already in the associated state, MUST run immediately.")]
    public async Task Client_Level_Event_Handlers_Should_Be_Informed_About_Ready_State_After_Registering()
    {
        var fixture = new Fixture();
        var eventHandler = Substitute.For<EventHandlerDelegate>();

        var myClient = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(myClient.GetMetadata().Name!, testProvider, TestContext.Current.CancellationToken);

        // add the event handler after the provider has already transitioned into the ready state
        myClient.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);

        eventHandler.Received().Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name));
    }

    [Fact]
    [Specification("5.1.3", "When a `provider` signals the occurrence of a particular `event`, event handlers on clients which are not associated with that provider MUST NOT run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    [Specification("5.2.3", "The `event details` MUST contain the `provider name` associated with the event.")]
    [Specification("5.2.4", "The `handler function` MUST accept a `event details` parameter.")]
    [Specification("5.2.7", "The `API` and `client` MUST provide a function allowing the removal of event handlers.")]
    public async Task Client_Level_Event_Handlers_Should_Be_Removable()
    {
        var fixture = new Fixture();

        var eventHandler = Substitute.For<EventHandlerDelegate>();

        var myClient = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());

        myClient.AddHandler(ProviderEventTypes.ProviderReady, eventHandler);

        var testProvider = new TestProvider();
        await Api.Instance.SetProviderAsync(myClient.GetMetadata().Name!, testProvider, TestContext.Current.CancellationToken);

        // wait for the first event to be received
        await Utils.AssertUntilAsync(
            _ => eventHandler.Received(1).Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name))
        );

        myClient.RemoveHandler(ProviderEventTypes.ProviderReady, eventHandler);

        // send another event from the provider - this one should not be received
        await testProvider.SendEventAsync(ProviderEventTypes.ProviderReady, TestContext.Current.CancellationToken);

        // wait a bit and make sure we only have received the first event, but nothing after removing the event handler
        await Utils.AssertUntilAsync(
            _ => eventHandler.Received(1).Invoke(Arg.Is<ProviderEventPayload>(payload => payload!.ProviderName == testProvider.GetMetadata().Name))
        );
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.7", "The `API` and `client` MUST provide a function allowing the removal of event handlers.")]
    public async Task Client_Level_Event_Handlers_Should_Be_Able_To_Remove_Themselves_During_Event_Delivery()
    {
        var fixture = new Fixture();

        var client = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());
        var provider = new TestProvider(fixture.Create<string>());
        await Api.Instance.SetProviderAsync(client.GetMetadata().Name!, provider, TestContext.Current.CancellationToken);

        var selfRemovals = 0;
        EventHandlerDelegate runOnce = null!;
        runOnce = _ =>
        {
            Interlocked.Increment(ref selfRemovals);
            client.RemoveHandler(ProviderEventTypes.ProviderConfigurationChanged, runOnce);
        };

        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, runOnce);

        var firstEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => firstEvent.TrySetResult(payload!));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.WaitOrTimeoutAsync(firstEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(1, Volatile.Read(ref selfRemovals));

        // later events must still be delivered, and the removed handler must not run again
        var secondEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => secondEvent.TrySetResult(payload!));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.WaitOrTimeoutAsync(secondEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(1, Volatile.Read(ref selfRemovals));

        // the event executor must still be reading its channel, otherwise setting a provider hangs
        await Utils.WaitOrTimeoutAsync(
            Api.Instance.SetProviderAsync(fixture.Create<string>(), new TestProvider(fixture.Create<string>()), TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken,
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.7", "The `API` and `client` MUST provide a function allowing the removal of event handlers.")]
    public async Task API_Level_Event_Handlers_Should_Be_Able_To_Remove_Themselves_During_Event_Delivery()
    {
        var fixture = new Fixture();
        var provider = new TestProvider(fixture.Create<string>());
        await Api.Instance.SetProviderAsync(provider, TestContext.Current.CancellationToken);

        var selfRemovals = 0;
        EventHandlerDelegate runOnce = null!;
        runOnce = _ =>
        {
            Interlocked.Increment(ref selfRemovals);
            Api.Instance.RemoveHandler(ProviderEventTypes.ProviderConfigurationChanged, runOnce);
        };

        Api.Instance.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, runOnce);

        var firstEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        Api.Instance.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => firstEvent.TrySetResult(payload!));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.WaitOrTimeoutAsync(firstEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(1, Volatile.Read(ref selfRemovals));

        var secondEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        Api.Instance.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => secondEvent.TrySetResult(payload!));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.WaitOrTimeoutAsync(secondEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(1, Volatile.Read(ref selfRemovals));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.7", "The `API` and `client` MUST provide a function allowing the removal of event handlers.")]
    public async Task Default_Provider_Event_Handlers_Should_Be_Able_To_Remove_Themselves_During_Event_Delivery()
    {
        var fixture = new Fixture();

        var provider = new TestProvider(fixture.Create<string>());
        await Api.Instance.SetProviderAsync(provider, TestContext.Current.CancellationToken);

        var client = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());

        var selfRemovals = 0;
        EventHandlerDelegate runOnce = null!;
        runOnce = _ =>
        {
            Interlocked.Increment(ref selfRemovals);
            client.RemoveHandler(ProviderEventTypes.ProviderConfigurationChanged, runOnce);
        };

        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, runOnce);

        var firstEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => firstEvent.TrySetResult(payload!));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.WaitOrTimeoutAsync(firstEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(1, Volatile.Read(ref selfRemovals));

        var secondEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => secondEvent.TrySetResult(payload!));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.WaitOrTimeoutAsync(secondEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(1, Volatile.Read(ref selfRemovals));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    public async Task Event_Handlers_Should_Not_Interrupt_Delivery_When_A_Handler_Registers_A_Handler_For_A_New_Client()
    {
        var fixture = new Fixture();

        var provider = new TestProvider(fixture.Create<string>());
        await Api.Instance.SetProviderAsync(provider, TestContext.Current.CancellationToken);

        var client = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());

        var registeringHandlerInvocations = 0;
        var newClientEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, _ =>
        {
            Interlocked.Increment(ref registeringHandlerInvocations);
            var newClient = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());
            newClient.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => newClientEvent.TrySetResult(payload!));
        });

        // registered after the mutating client so it is only reached once the handler list has been mutated
        var existingClient = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());
        var existingClientEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondExistingClientEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        var existingClientInvocations = 0;
        existingClient.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload =>
        {
            if (Interlocked.Increment(ref existingClientInvocations) == 1)
            {
                existingClientEvent.TrySetResult(payload!);
            }
            else
            {
                secondExistingClientEvent.TrySetResult(payload!);
            }
        });

        var otherHandlerEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => otherHandlerEvent.TrySetResult(payload!));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.WaitOrTimeoutAsync(otherHandlerEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        await Utils.WaitOrTimeoutAsync(existingClientEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(1, Volatile.Read(ref registeringHandlerInvocations));

        var secondEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload => secondEvent.TrySetResult(payload!));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);

        await Utils.WaitOrTimeoutAsync(secondEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        await Utils.WaitOrTimeoutAsync(secondExistingClientEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        await Utils.WaitOrTimeoutAsync(newClientEvent.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(2, Volatile.Read(ref registeringHandlerInvocations));
        Assert.Equal(2, Volatile.Read(ref existingClientInvocations));
    }

    [Fact]
    [Specification("5.1.2", "When a `provider` signals the occurrence of a particular `event`, the associated `client` and `API` event handlers MUST run.")]
    [Specification("5.2.1", "The `client` MUST provide a function for associating `handler functions` with a particular `provider event type`.")]
    public async Task Event_Handlers_Should_Not_Interrupt_Delivery_When_A_Handler_Registers_A_Named_Provider()
    {
        var fixture = new Fixture();
        var cancellationToken = TestContext.Current.CancellationToken;

        var provider = new TestProvider(fixture.Create<string>());
        await Api.Instance.SetProviderAsync(provider, cancellationToken);

        var namedDomain = fixture.Create<string>();
        var namedClient = Api.Instance.GetClient(namedDomain, fixture.Create<string>());
        await Api.Instance.SetProviderAsync(namedDomain, provider, cancellationToken);

        // the provider is also the default, so this client's handler runs after the named client's handler
        var existingClient = Api.Instance.GetClient(fixture.Create<string>(), fixture.Create<string>());

        var registeringHandlerInvocations = 0;
        Task? registration = null;
        namedClient.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, _ =>
        {
            if (Interlocked.Increment(ref registeringHandlerInvocations) == 1)
            {
                registration = Api.Instance.SetProviderAsync(
                    fixture.Create<string>(),
                    new TestProvider(fixture.Create<string>()),
                    cancellationToken);
            }
        });

        var firstEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEvent = new TaskCompletionSource<ProviderEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        var existingClientInvocations = 0;
        existingClient.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, payload =>
        {
            if (Interlocked.Increment(ref existingClientInvocations) == 1)
            {
                firstEvent.TrySetResult(payload!);
            }
            else
            {
                secondEvent.TrySetResult(payload!);
            }
        });

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, cancellationToken);

        await Utils.WaitOrTimeoutAsync(firstEvent.Task, cancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(1, Volatile.Read(ref registeringHandlerInvocations));

        await provider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, cancellationToken);

        await Utils.WaitOrTimeoutAsync(secondEvent.Task, cancellationToken, TimeSpan.FromSeconds(5));
        Assert.Equal(2, Volatile.Read(ref registeringHandlerInvocations));
        Assert.Equal(2, Volatile.Read(ref existingClientInvocations));
        await Utils.WaitOrTimeoutAsync(registration!, cancellationToken, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void RegisterClientFeatureProvider_WhenCalledWithNullProvider_DoesNotThrowException()
    {
        // Arrange
        var eventExecutor = new EventExecutor();
        string client = "testClient";
        FeatureProvider? provider = null;

        // Act
        var exception = Record.Exception(() => eventExecutor.RegisterClientFeatureProvider(client, provider));

        // Assert
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(ProviderEventTypes.ProviderError, ProviderStatus.Error)]
    [InlineData(ProviderEventTypes.ProviderReady, ProviderStatus.Ready)]
    [InlineData(ProviderEventTypes.ProviderStale, ProviderStatus.Stale)]
    [Specification("5.3.5", "If the provider emits an event, the value of the client's provider status MUST be updated accordingly.")]
    public async Task Provider_Events_Should_Update_ProviderStatus(ProviderEventTypes type, ProviderStatus status)
    {
        var provider = new TestProvider();
        await Api.Instance.SetProviderAsync("5.3.5", provider, TestContext.Current.CancellationToken);
        _ = provider.SendEventAsync(type, TestContext.Current.CancellationToken);
        await Utils.AssertUntilAsync(_ => Assert.True(provider.Status == status));
    }

    [Fact]
    public async Task Canceled_Shutdown_Does_Not_Wait_For_Queued_Events()
    {
        // Not the singleton, so that the blocked handler cannot affect other tests.
        var api = new Api();
        var logger = new FakeLogger();
        api.SetLogger(logger);

        var handlerStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseHandler = new ManualResetEventSlim();
        api.AddHandler(ProviderEventTypes.ProviderConfigurationChanged, _ =>
        {
            handlerStarted.TrySetResult(true);
            releaseHandler.Wait();
        });

        var testProvider = new TestProvider();
        await api.SetProviderAsync(testProvider, TestContext.Current.CancellationToken);

        try
        {
            await testProvider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);
            await Utils.WaitOrTimeoutAsync(handlerStarted.Task, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));

            // The channels of the provider and of the API hold one event each. The third event only fits
            // into the provider's channel after the first one is queued behind the running handler.
            for (var i = 0; i < 3; i++)
            {
                await testProvider.SendEventAsync(ProviderEventTypes.ProviderConfigurationChanged, TestContext.Current.CancellationToken);
            }

            using var cancellationTokenSource = new CancellationTokenSource();
            var shutdown = api.ShutdownAsync(cancellationTokenSource.Token);
            Assert.False(shutdown.IsCompleted);

            cancellationTokenSource.Cancel();
            await Utils.WaitOrTimeoutAsync(shutdown, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(5));

            var record = Assert.Single(logger.Collector.GetSnapshot());
            Assert.Equal(101, record.Id);
            Assert.Equal(LogLevel.Warning, record.Level);
        }
        finally
        {
            releaseHandler.Set();
        }
    }
}
