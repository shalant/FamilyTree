using Microsoft.Playwright;

namespace FamilyTree.E2E.Tests;

public class HealthCheckTests(E2eAppFixture fixture) : E2eTestBase(fixture)
{
    [Fact]
    public async Task Health_AnswersASignedOutCaller_WithOneWord()
    {
        await using var api = await Fixture.Playwright.APIRequest.NewContextAsync(new()
        {
            BaseURL = Fixture.BaseUrl,
            IgnoreHTTPSErrors = true,
        });

        var response = await api.GetAsync("/health");

        Assert.Equal(200, response.Status);
        Assert.Equal("Healthy", await response.TextAsync());
    }
}
