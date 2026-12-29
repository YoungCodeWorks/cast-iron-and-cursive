using System.Net;
using System.Net.Http.Json;
using Xunit;

public partial class AppHostTests
{
    [Fact]
    public async Task KeyRotationPreservesDraftAccessAndRestartsRespectRevocation()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        using var owner = fixture.Session();
        await fixture.Login(owner);
        var guestCookies = new CookieContainer();
        var linkedCookies = new CookieContainer();
        using var guest = fixture.Session(guestCookies);
        using var linked = fixture.Session(linkedCookies);
        var guestId = (await Read(await Accept(guest, await Invite(owner, "June")))).GetProperty("id").GetGuid();
        var linkedId = (await Read(await Accept(linked, await Invite(owner, "Nell")))).GetProperty("id").GetGuid();
        await fixture.LinkEmail(linked, "nell-durable");
        var guestDraft = await SaveDraft(guest, "Peach jam");
        var linkedDraft = await SaveDraft(linked, "Plum cake");

        await fixture.RotateAndRestartApiAsync("B", token, (guestCookies, guestId), (linkedCookies, linkedId));

        await CheckDraft(guest, guestDraft, "Peach jam");
        await CheckDraft(linked, linkedDraft, "Plum cake");
        var replacement = await Read(await owner.PostAsync($"/api/members/{guestId}/invite", null, token));
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/members/{linkedId}/access", token)).StatusCode);
        await CheckRevoked();

        var cookies = new CookieContainer();
        using var newDevice = fixture.Session(cookies);
        await Read(await Accept(newDevice, replacement));
        await fixture.CheckNewCertificateAsync(cookies, guestId, "B", token);
        await fixture.RotateAndRestartApiAsync("A", token, (cookies, guestId));
        var latestCookies = new CookieContainer();
        using var latest = fixture.Session(latestCookies);
        var latestId = (await Read(await Accept(latest, await Invite(owner, "Alex")))).GetProperty("id").GetGuid();
        await fixture.CheckNewCertificateAsync(latestCookies, latestId, "A", token);

        await CheckRevoked();
        await CheckDraft(newDevice, guestDraft, "Peach jam");
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/members", token)).StatusCode);

        async Task<Guid> SaveDraft(HttpClient client, string title)
        {
            var id = Guid.NewGuid();
            await Read(await client.PutAsJsonAsync($"/api/recipes/{id}", new { action = "save", version = 0, title }, token));
            return id;
        }

        async Task CheckDraft(HttpClient client, Guid id, string title)
        {
            var recipes = await Read(await client.GetAsync("/api/recipes", token));
            var draft = Assert.Single(recipes.GetProperty("mine").EnumerateArray());
            Assert.Equal(id, draft.GetProperty("id").GetGuid());
            Assert.Equal(title, draft.GetProperty("title").GetString());
            Assert.Equal("draft", draft.GetProperty("status").GetString());
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/members", token)).StatusCode);
        }

        async Task CheckRevoked()
        {
            foreach (var client in new[] { guest, linked })
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/recipes", token)).StatusCode);
        }
    }
}
