using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;
using Xunit;

public partial class AppHostTests
{
    private static async Task<JsonElement> DirectoryEntry(HttpClient owner, Guid id) =>
        (await Read(await owner.GetAsync("/api/members"))).EnumerateArray()
            .Single(m => m.GetProperty("id").GetGuid() == id);

    [Fact]
    public async Task OnlyFamilyManagersCanRemoveContributorsAndExplicitlyReinviteThem()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        var profile = (await Read(await owner.GetAsync("/api/me"))).GetProperty("member");
        var family = profile.GetProperty("familyId").GetGuid();
        var ownerId = profile.GetProperty("id").GetGuid();
        await using var db = fixture.OpenCookbook();
        var other = new FamilyRow { Id = Guid.NewGuid(), Name = "Other family" };
        var manager = new MemberRow { FamilyId = family, Name = "Manager", Role = "organizer", DescopeIssuer = fixture.Provider, DescopeSubject = "manager" };
        db.AddRange(other, manager, new MemberRow
        {
            FamilyId = other.Id, Name = "Visitor", Role = "owner", DescopeIssuer = fixture.Provider, DescopeSubject = "visitor"
        });
        await db.SaveChangesAsync();
        using var organizer = fixture.Session();
        await fixture.Login(organizer, "manager");
        using var visitor = fixture.Session();
        using var reader = await Contributor(owner, "Reader");
        var invitation = await Invite(owner, "June");
        var id = invitation.GetProperty("memberId").GetGuid();
        var path = $"/api/members/{id}";
        Assert.Equal("pending", (await DirectoryEntry(owner, id)).GetProperty("access").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.DeleteAsync(path + "/access")).StatusCode);
        await fixture.Login(visitor, "visitor");
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.DeleteAsync(path + "/access")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.DeleteAsync(path + "/access")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await organizer.DeleteAsync($"/api/members/{ownerId}/access")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync($"/api/members/{manager.Id}/access")).StatusCode);

        var attempts = await Task.WhenAll(organizer.DeleteAsync(path + "/access"), owner.DeleteAsync(path + "/access"));
        Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.NotFound);
        var removed = await DirectoryEntry(owner, id);
        Assert.Equal("removed", removed.GetProperty("access").GetString());
        var removalId = removed.GetProperty("removalId").GetGuid();
        using var signedOut = fixture.Session();
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(signedOut, invitation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync(path + "/invite", null)).StatusCode);
        Task<HttpResponseMessage> Restore(HttpClient caller, bool identityVerified = true) =>
            caller.PostAsJsonAsync(path + "/restore", new { removalId, identityVerified });
        Assert.Equal(HttpStatusCode.Unauthorized, (await Restore(signedOut)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Restore(reader)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Restore(visitor)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Restore(owner, false)).StatusCode);
        var restores = await Task.WhenAll(Restore(owner), Restore(organizer));
        var fresh = await Read(Assert.Single(restores, r => r.IsSuccessStatusCode));
        Assert.Single(restores, r => r.StatusCode == HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(signedOut, invitation)).StatusCode);
        var returned = await Read(await Accept(signedOut, fresh));
        Assert.Equal(id, returned.GetProperty("id").GetGuid());
        Assert.Equal("active", (await DirectoryEntry(owner, id)).GetProperty("access").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await organizer.DeleteAsync(path + "/access")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Restore(owner)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync("/api/recipes")).StatusCode);
    }

    [Fact]
    public async Task RevokingAnUnusedLinkIsIdempotentAndDoesNotEndAnAcceptedSession()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        var invite = await Invite(owner, "Revoke retry");
        var id = invite.GetProperty("memberId").GetGuid();
        var path = $"/api/members/{id}/invite";
        for (var attempt = 0; attempt < 2; attempt++)
            Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(path)).StatusCode);
        Assert.Equal("cancelled", (await DirectoryEntry(owner, id)).GetProperty("access").GetString());
        using var guest = fixture.Session();
        await Read(await Accept(guest, await Read(await owner.PostAsync(path, null))));
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(path)).StatusCode);
        Assert.Equal("active", (await DirectoryEntry(owner, id)).GetProperty("access").GetString());
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync("/api/recipes")).StatusCode);
    }

    [Fact]
    public async Task RestoredBackupMustHaveRemovalsReappliedBeforeReopening()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        var pending = await Invite(owner, "Pending at backup");
        var pendingId = pending.GetProperty("memberId").GetGuid();
        using var linked = await Contributor(owner, "Linked at backup");
        await fixture.LinkEmail(linked, "prior-account");
        var linkedId = (await Read(await linked.GetAsync("/api/me"))).GetProperty("member").GetProperty("id").GetGuid();
        await using var db = fixture.OpenCookbook();
        var snapshot = await db.Set<MemberRow>().AsNoTracking()
            .Where(m => m.Id == linkedId || m.Id == pendingId).ToArrayAsync();
        Assert.Equal(2, snapshot.Length);
        async Task ApplyRemovals()
        {
            foreach (var row in snapshot)
                Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/members/{row.Id}/access")).StatusCode);
        }
        await ApplyRemovals();
        db.UpdateRange(snapshot);
        await db.SaveChangesAsync();
        await ApplyRemovals();
        using var visitor = fixture.Session();
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(visitor, pending)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await linked.GetAsync("/api/recipes")).StatusCode);
        await fixture.Login(visitor, "prior-account", allowed: false);
    }

    [Fact]
    public async Task RemovalRacingAReplacementLeavesNoLiveLink()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        var invite = await Invite(owner, "Racing replacement");
        var id = invite.GetProperty("memberId").GetGuid();
        var path = $"/api/members/{id}";
        var replace = owner.PostAsync(path + "/invite", null);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(path + "/access")).StatusCode);
        using var visitor = fixture.Session();
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(visitor, invite)).StatusCode);
        using var result = await replace;
        if (result.IsSuccessStatusCode)
            Assert.Equal(HttpStatusCode.BadRequest, (await Accept(visitor, await Read(result))).StatusCode);
        else
            Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
        Assert.Equal("removed", (await DirectoryEntry(owner, id)).GetProperty("access").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemovalEndsDeviceAccessAndPendingDescopeCallbacksButKeepsWork(bool linked)
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        var cookies = new CookieContainer();
        using var phone = fixture.Session(cookies);
        var guest = await Read(await Accept(phone, await Invite(owner, "Card writer")));
        var id = guest.GetProperty("id").GetGuid();
        var subject = "writer-" + id;
        using var laptop = fixture.Session();
        if (linked)
        {
            await fixture.LinkEmail(phone, subject);
            await fixture.Login(laptop, subject);
        }
        else
        {
            laptop.DefaultRequestHeaders.Add("Cookie", cookies.GetCookieHeader(fixture.Api));
        }
        using var returning = fixture.Session();
        var callback = await fixture.BeginLogin(linked ? returning : phone, subject);
        using var reader = await Contributor(owner, "Still here");
        var path = $"/api/recipes/{Guid.NewGuid()}";
        await Read(await phone.PutAsJsonAsync(path, new { action = "save", version = 0, title = "Buns" }));
        var card = Card();
        var draft = await Read(await Upload(phone, $"{path}/uploads/{Guid.NewGuid()}?version=1&kind=card", card));
        var preview = $"{path}/photos/{draft.GetProperty("photos")[0].GetProperty("id").GetGuid()}";
        await Read(await phone.PutAsJsonAsync(path, new
        {
            action = "submit", version = 2, author = "Nan", ingredients = "Flour", directions = "Mix"
        }));
        await Read(await owner.PutAsJsonAsync(path, new { action = "approve", version = 3 }));
        var saved = $"/api/recipes/{Guid.NewGuid()}";
        await Read(await phone.PutAsJsonAsync(saved, new { action = "save", version = 0, title = "Private draft" }));
        Assert.Equal(card, await laptop.GetByteArrayAsync(preview + "?original=true"));
        var memberPath = $"/api/members/{id}";
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(memberPath + "/access")).StatusCode);
        using var finish = await (linked ? returning : phone).GetAsync(callback);
        Assert.Equal("/?auth=email-failed", finish.Headers.Location?.OriginalString);
        await fixture.Login(returning, subject, allowed: false);
        foreach (var device in new[] { phone, laptop })
        {
            Assert.Equal(JsonValueKind.Null, (await Read(await device.GetAsync("/api/me"))).GetProperty("member").ValueKind);
            foreach (var url in new[] { "/api/recipes", path, saved, preview, preview + "?original=true" })
                Assert.Equal(HttpStatusCode.Unauthorized, (await device.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await device.PutAsJsonAsync(saved, new { action = "save", version = 1 })).StatusCode);
        }
        var published = await Read(await reader.GetAsync(path));
        Assert.Equal("Card writer", published.GetProperty("submitter").GetString());
        Assert.Equal("Nan", published.GetProperty("author").GetString());
        Assert.Equal(card, await reader.GetByteArrayAsync(preview + "?original=true"));
        var restore = await Read(await owner.PostAsJsonAsync(memberPath + "/restore", new
        {
            removalId = (await DirectoryEntry(owner, id)).GetProperty("removalId"), identityVerified = true
        }));
        await fixture.Login(returning, subject, allowed: false);
        await Read(await Accept(returning, restore));
        var mine = (await Read(await returning.GetAsync("/api/recipes"))).GetProperty("mine");
        Assert.Contains(mine.EnumerateArray(), r => r.GetProperty("title").GetString() == "Private draft");
        Assert.Equal(HttpStatusCode.Unauthorized, (await laptop.GetAsync(path)).StatusCode);
    }
}
