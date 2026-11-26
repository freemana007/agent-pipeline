using PactNet;
using PactNet.Infrastructure.Outputters;
using PactNet.Verifier;

using Xunit.Abstractions;

namespace TaskList.ProviderTests;

public class ProviderContractTests : IClassFixture<ProviderFixture>
{
    private readonly ProviderFixture _fixture;
    private readonly ITestOutputHelper _output;

    public ProviderContractTests(ProviderFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [Fact]
    public void Task_list_api_honours_the_client_pact()
    {
        var pactPath = Path.Combine(AppContext.BaseDirectory, "pacts", "TaskList.Client-TaskList.Api.json");
        Assert.True(File.Exists(pactPath), "Missing pact file at " + pactPath + ". Run the consumer tests and commit pacts/.");

        using var verifier = new PactVerifier("TaskList.Api", new PactVerifierConfig
        {
            LogLevel = PactLogLevel.Information,
            Outputters = [new XunitOutput(_output)],
        });

        verifier
            .WithHttpEndpoint(_fixture.ServerUri)
            .WithFileSource(new FileInfo(pactPath))
            .WithProviderStateUrl(new Uri(_fixture.ServerUri, "/provider-states"))
            .Verify();
    }
}

internal sealed class XunitOutput : IOutput
{
    private readonly ITestOutputHelper _output;

    public XunitOutput(ITestOutputHelper output)
    {
        _output = output;
    }

    public void WriteLine(string line)
    {
        _output.WriteLine(line);
    }
}
