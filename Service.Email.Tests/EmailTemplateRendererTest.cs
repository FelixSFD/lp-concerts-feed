namespace Service.Email.Tests;

public class EmailTemplateRendererTest
{
    [Fact]
    public async Task CanRender()
    {
        var sut = new EmailTemplateRenderer(Path.Combine(AppContext.BaseDirectory, "Templates"), "https://lpshows.live");
        var result = await sut.RenderAsync("setlist-game-result", new
        {
            username = "testuser", rank = 1, total_points = 10, correct_positions = 2, correct_songs = 3, root_url = "https://lpshows.live", email_identifier = "test-email"
        });

        Assert.Contains("Hello <strong>testuser</strong>", result);
        Assert.Contains("#1", result);
        Assert.Contains("Total points", result);
        Assert.Contains("LP Concert Calendar logo", result);
        Assert.Contains("LP Concert Calendar</a>", result);
        Assert.Contains("=test-email", result);
    }
}