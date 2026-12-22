using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Recipes;

public static class RecipeModule
{
    public static void AddRecipePhotos(this IServiceCollection services) =>
        services.AddSingleton<PhotoBucket>();

    public static void MapRecipes(this WebApplication app)
    {
        var recipes = app.MapGroup("/api/recipes").WithTags("Recipes");
        ListRecipes.Map(recipes);
        ReadRecipe.Map(recipes);
        ChangeRecipe.Map(recipes);
        UploadPhoto.Map(recipes);
        SkipPhoto.Map(recipes);
        ReadPhoto.Map(recipes);
    }

    public static void AddPreviewRecipes(DbContext db, Guid book, Guid sam, Guid lou)
    {
        db.AddRange(
            new RecipeRevision
            {
                FamilyId = book, RecipeId = Guid.NewGuid(), Version = 1, SubmitterId = sam, ChangedBy = sam,
                Status = "approved", Title = "Skillet Cornbread", Author = "Aunt June", Section = "Breads",
                Ingredients = "1 cup cornmeal\n1 cup flour\n1 tbsp baking powder\n½ tsp salt\n1 cup milk\n1 egg\n¼ cup melted butter",
                Directions = "Heat a greased 9-inch skillet in the oven.\n" +
                    "Mix dry ingredients. Whisk milk, egg and butter together and fold into the dry mixture.\n" +
                    "Pour into the hot skillet and bake until golden, 20–25 minutes.",
                Yield = "8 wedges", Temperature = "400°F", Timing = "35 minutes",
                Story = "June always saved the crispiest wedge for the cook."
            },
            new RecipeRevision
            {
                FamilyId = book, RecipeId = Guid.NewGuid(), Version = 1, SubmitterId = lou, ChangedBy = sam,
                Status = "approved", Title = "Sunday Apple Crisp", Author = "Grandpa Ray", Section = "Desserts",
                Ingredients = "4 apples, sliced\n1 tbsp lemon juice\n½ cup rolled oats\n¼ cup flour\n¼ cup brown sugar\n3 tbsp cold butter",
                Directions = "Toss apples with lemon juice in a small baking dish.\n" +
                    "Rub butter into the oats, flour and sugar. Scatter over the apples.\n" +
                    "Bake until the fruit bubbles at the edges, about 35 minutes.",
                Yield = "4 servings", Temperature = "375°F", Timing = "45 minutes",
                Story = "Ray used the windfalls from the two trees behind the shed."
            },
            new RecipeRevision
            {
                FamilyId = book, RecipeId = Guid.NewGuid(), Version = 1, SubmitterId = sam, ChangedBy = sam,
                Status = "approved", Title = "Summer Peach Cobbler", Author = "Nell", Section = "Desserts",
                Ingredients = "4 cups sliced peaches\n½ cup sugar\n1 cup self-rising flour\n¾ cup milk\n¼ cup melted butter",
                Directions = "Spread the peaches in a buttered baking dish.\n" +
                    "Stir the sugar, flour, milk and butter together. Spoon over the fruit.\n" +
                    "Bake until the top is golden and the peaches bubble at the edges, about 40 minutes.",
                Yield = "6 servings", Temperature = "375°F", Timing = "55 minutes",
                Story = "We always picked the ripest peaches for this one."
            },
            new RecipeRevision
            {
                FamilyId = book, RecipeId = Guid.NewGuid(), Version = 1, SubmitterId = lou, ChangedBy = lou,
                Status = "pending", Title = "Honey Peach Lemonade", Author = "Lou", Section = "Drinks",
                Ingredients = "2 ripe peaches, pitted\n3 tbsp honey\n½ cup lemon juice\n1 1/2 cups cold water",
                Directions = "Blend the peaches with the honey and lemon juice.\n" +
                    "Stir in cold water and pour over ice.",
                Yield = "4 glasses", Temperature = "", Timing = "10 minutes",
                Story = "Our first pitcher of the summer goes out to the porch."
            });
    }
}

internal sealed record Recipe(Guid Id, int Version, string Submitter,
    [property: AllowedValues("draft", "pending", "approved", "returned", "archived")] string Status, string? Reason,
    string Title, string Author, string Section, string Ingredients, string Directions,
    string Yield, string Temperature, string Timing, string Story, RecipePhoto[] Photos);

internal sealed record RecipePhoto(Guid Id,
    [property: AllowedValues("card", "dish", "family")] string Kind,
    [property: MaxLength(300)] string Caption);

internal sealed record RecipeError(string Error)
{
    internal static IResult Result(int status, string error) =>
        Results.Json(new RecipeError(error), statusCode: status);
}
