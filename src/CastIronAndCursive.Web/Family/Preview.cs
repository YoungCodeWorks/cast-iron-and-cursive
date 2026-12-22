using System.Net;
using Npgsql;

namespace CastIronAndCursive.Web;

public static partial class FamilyAccess
{
    public static bool UsePreview(WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        if (!builder.Environment.IsDevelopment() ||
            !string.IsNullOrWhiteSpace(config["Authentication:Google:ClientId"]) ||
            !string.IsNullOrWhiteSpace(config["Authentication:Google:ClientSecret"]) ||
            !string.IsNullOrWhiteSpace(config["Family:OwnerEmail"]) ||
            string.IsNullOrWhiteSpace(config.GetConnectionString("preview")))
            return false;

        var sample = new NpgsqlConnectionStringBuilder(config.GetConnectionString("preview"));
        var primary = new NpgsqlConnectionStringBuilder(config.GetConnectionString("cookbook"));
        return sample.Database == "cookbook_preview" && primary.Database == "cookbook" &&
            sample.Host is "localhost" or "127.0.0.1" or "::1" &&
            sample.Host == primary.Host && sample.Port == primary.Port;
    }

    public static bool IsLocal(HttpContext context) =>
        context.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]" &&
        context.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip);

    private static async Task<IResult> EnterPreviewAsync(
        string role, HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        if (role is not ("organizer" or "contributor"))
            return Results.NotFound();

        await using var command = db.CreateCommand("""
            SELECT id, family_id, session_version, google_subject FROM members
            WHERE role = $1 AND google_subject = 'preview:' || $1
            """);
        command.Parameters.AddWithValue(role);
        await using var row = await command.ExecuteReaderAsync(token);
        if (!await row.ReadAsync(token))
            return Results.NotFound();

        await SignInAsync(context, row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), row.GetString(3));
        return Results.NoContent();
    }

    public static async Task SeedPreviewAsync(NpgsqlDataSource db)
    {
        await using var seed = db.CreateCommand("""
            DO $$
            DECLARE
                book uuid := gen_random_uuid();
                sam uuid := gen_random_uuid();
                lou uuid := gen_random_uuid();
            BEGIN
                PERFORM pg_advisory_xact_lock(hashtext('cast-iron-and-cursive/preview'));
                IF current_database() <> 'cookbook_preview' OR EXISTS (SELECT FROM families) THEN
                    RETURN;
                END IF;

                INSERT INTO families (id, name) VALUES (book, 'The Orchard Table');
                INSERT INTO members (id, family_id, name, role, google_subject) VALUES
                    (sam, book, 'Sam', 'organizer', 'preview:organizer'),
                    (lou, book, 'Lou', 'contributor', 'preview:contributor');

                INSERT INTO recipe_revisions (family_id, recipe_id, version, submitter_id, changed_by,
                    status, title, author, section, ingredients, directions, recipe_yield, temperature, timing, story)
                VALUES
                    (book, gen_random_uuid(), 1, sam, sam, 'approved', 'Skillet Cornbread', 'Aunt June', 'Breads',
                     E'1 cup cornmeal\n1 cup flour\n1 tbsp baking powder\n½ tsp salt\n1 cup milk\n1 egg\n¼ cup melted butter',
                     E'Heat a greased 9-inch skillet in the oven.\nMix dry ingredients. Whisk milk, egg and butter together and fold into the dry mixture.\nPour into the hot skillet and bake until golden, 20–25 minutes.',
                     '8 wedges', '400°F', '35 minutes', 'June always saved the crispiest wedge for the cook.'),
                    (book, gen_random_uuid(), 1, lou, sam, 'approved', 'Sunday Apple Crisp', 'Grandpa Ray', 'Desserts',
                     E'4 apples, sliced\n1 tbsp lemon juice\n½ cup rolled oats\n¼ cup flour\n¼ cup brown sugar\n3 tbsp cold butter',
                     E'Toss apples with lemon juice in a small baking dish.\nRub butter into the oats, flour and sugar. Scatter over the apples.\nBake until the fruit bubbles at the edges, about 35 minutes.',
                     '4 servings', '375°F', '45 minutes', 'Ray used the windfalls from the two trees behind the shed.'),
                    (book, gen_random_uuid(), 1, sam, sam, 'approved', 'Summer Peach Cobbler', 'Nell', 'Desserts',
                     E'4 cups sliced peaches\n½ cup sugar\n1 cup self-rising flour\n¾ cup milk\n¼ cup melted butter',
                     E'Spread the peaches in a buttered baking dish.\nStir the sugar, flour, milk and butter together. Spoon over the fruit.\nBake until the top is golden and the peaches bubble at the edges, about 40 minutes.',
                     '6 servings', '375°F', '55 minutes', 'We always picked the ripest peaches for this one.'),
                    (book, gen_random_uuid(), 1, lou, lou, 'pending', 'Honey Peach Lemonade', 'Lou', 'Drinks',
                     E'2 ripe peaches, pitted\n3 tbsp honey\n½ cup lemon juice\n1 1/2 cups cold water',
                     E'Blend the peaches with the honey and lemon juice.\nStir in cold water and pour over ice.',
                     '4 glasses', '', '10 minutes', 'Our first pitcher of the summer goes out to the porch.');
            END $$;
            """);
        await seed.ExecuteNonQueryAsync();
    }
}
