namespace Service.Email.Tests;

public class EmailTemplateRendererTest
{
    [Fact]
    public async Task CanRender()
    {
        var sut = new EmailTemplateRenderer(Path.Combine(AppContext.BaseDirectory, "Templates"));
        var result = await sut.RenderAsync("setlist-game-result", new
        {
            username = "testuser", rank = 1, total_points = 10, correct_positions = 2, correct_songs = 3
        });

        Assert.Contains("Hello testuser", result);
        Assert.Contains("#1", result);
        Assert.Contains("Total points", result);
        Assert.Contains(">10</p>", result);
        Assert.Contains("LP Concert Calendar logo", result);
        Assert.Contains("LP Concert Calendar</a>", result);
    }
}