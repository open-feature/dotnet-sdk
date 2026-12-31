using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace OpenFeature.IntegrationTests;

public class HostShutdownIntegrationTest
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VerifyHostStopsWithinShutdownTimeoutWhenProviderHangsAsync(bool providerHonorsToken)
    {
        // Arrange
        var providerToken = CancellationToken.None;
        var provider = Substitute.For<FeatureProvider>();
        provider.ShutdownAsync(Arg.Any<CancellationToken>()).Returns(callInfo =>
        {
            providerToken = callInfo.Arg<CancellationToken>();
            return Task.Delay(Timeout.Infinite, providerHonorsToken ? providerToken : CancellationToken.None);
        });

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(1));
        builder.Services.AddOpenFeature(featureBuilder => featureBuilder.AddProvider(_ => provider));

        await using var app = builder.Build();
        await app.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        // Act
        // Throws a TimeoutException if the host is still waiting long after its shutdown timeout.
        await app.StopAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ConfigureAwait(true);

        // Assert
        Assert.True(providerToken.IsCancellationRequested);
    }
}
