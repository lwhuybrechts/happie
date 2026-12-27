#r "nuget: Azure.Data.Tables, 12.9.0"
#r "nuget: BCrypt.Net-Next, 4.2.0"
// The public dish index uses the real hasher and grouper, so build the API first: dotnet build Happie.Api
#r "../../Happie.Api/bin/Debug/net10.0/Happie.Shared.dll"
// The module initializer of Happie.Api (Sentry build properties) needs the Sentry assembly.
#r "../../Happie.Api/bin/Debug/net10.0/Sentry.dll"
#r "../../Happie.Api/bin/Debug/net10.0/Happie.Api.dll"

#nullable enable

using System.Security.Cryptography;
using System.Text;
using Azure.Data.Tables;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Services;
using Happie.Shared.Domain;

const string ConnectionString = "UseDevelopmentStorage=true";
const string HouseholdId = "00000000-0000-0000-0000-000000000001";

// Seed Households table.
var householdsClient = new TableClient(ConnectionString, "Households");
householdsClient.CreateIfNotExists();

var household = new TableEntity("households", HouseholdId)
{
    // bcrypt hash of "happie" (cost 11).
    ["Name"] = "Test Household",
    ["PasswordHash"] = "$2a$11$qa7dtLgVeLxVbxunMy2n2OIQXU8mZx5K8C4okHgF8LdbejOpXRboi"
};
householdsClient.UpsertEntity(household);
Console.WriteLine($"Upserted household: Test Household ({HouseholdId})");

// Seed Housemates table.
var housematesClient = new TableClient(ConnectionString, "Housemates");
housematesClient.CreateIfNotExists();

var alice = new TableEntity(HouseholdId, "00000000-0000-0000-0000-000000000002")
{
    ["Name"] = "Alice",
    ["Color"] = "#EF5350",
    ["IsDeleted"] = false
};
housematesClient.UpsertEntity(alice);
Console.WriteLine("Upserted housemate: Alice (#EF5350)");

var bob = new TableEntity(HouseholdId, "00000000-0000-0000-0000-000000000003")
{
    ["Name"] = "Bob",
    ["Color"] = "#1E88E5",
    ["IsDeleted"] = false
};
housematesClient.UpsertEntity(bob);
Console.WriteLine("Upserted housemate: Bob (#1E88E5)");

// Seed SavedDishes table.
var savedDishesClient = new TableClient(ConnectionString, "SavedDishes");
savedDishesClient.CreateIfNotExists();

var savedDish1 = new TableEntity(HouseholdId, "00000000-0000-0000-0000-000000000010")
{
    ["Description"] = "Pasta",
    ["IsDeleted"] = false
};
savedDishesClient.UpsertEntity(savedDish1);
Console.WriteLine("Upserted saved dish: Pasta");

var savedDish2 = new TableEntity(HouseholdId, "00000000-0000-0000-0000-000000000011")
{
    ["Description"] = "Pizza",
    ["IsDeleted"] = false
};
savedDishesClient.UpsertEntity(savedDish2);
Console.WriteLine("Upserted saved dish: Pizza");

var savedDish3 = new TableEntity(HouseholdId, "00000000-0000-0000-0000-000000000012")
{
    ["Description"] = "Stamppot",
    ["IsDeleted"] = false
};
savedDishesClient.UpsertEntity(savedDish3);
Console.WriteLine("Upserted saved dish: Stamppot");

// Seed DayPlanDishLinks table with some dishes on recent dates.
var linksClient = new TableClient(ConnectionString, "DayPlanDishLinks");
linksClient.CreateIfNotExists();

const string PastaId = "00000000-0000-0000-0000-000000000010";
const string PizzaId = "00000000-0000-0000-0000-000000000011";
const string StamppotId = "00000000-0000-0000-0000-000000000012";
const string AliceId = "00000000-0000-0000-0000-000000000002";
const string BobId = "00000000-0000-0000-0000-000000000003";

// Generate dates: today minus 1..30 days.
var today = DateTime.Today;
var dates = Enumerable.Range(1, 30).Select(x => today.AddDays(-x).ToString("yyyy-MM-dd")).ToList();

// Link dishes to days: Pasta on days 1-12, Pizza on days 5-20, Stamppot on days 15-28.
void SeedLink(string date, string dishId, int sortOrder)
{
    var entity = new TableEntity(HouseholdId, $"{date}_{dishId}") { ["SortOrder"] = sortOrder };
    linksClient.UpsertEntity(entity);
}

for (int i = 0; i < 12; i++) SeedLink(dates[i], PastaId, 0);
for (int i = 4; i < 20; i++) SeedLink(dates[i], PizzaId, i < 12 ? 1 : 0);
for (int i = 14; i < 28; i++) SeedLink(dates[i], StamppotId, i < 20 ? 1 : 0);
Console.WriteLine("Seeded DayPlanDishLinks (Pasta: 12 days, Pizza: 16 days, Stamppot: 14 days)");

// Seed AttendanceRecords table with attendance and chef assignments.
var attendanceClient = new TableClient(ConnectionString, "AttendanceRecords");
attendanceClient.CreateIfNotExists();

void SeedAttendance(string date, string housemateId, string status, bool isChef)
{
    var entity = new TableEntity(HouseholdId, $"{date}_{housemateId}")
    {
        ["HousemateId"] = Guid.Parse(housemateId),
        ["Status"] = status,
        ["IsChef"] = isChef,
        ["LastModified"] = DateTimeOffset.UtcNow
    };
    attendanceClient.UpsertEntity(entity);
}

// Alice: eating in most days (1-25), chef on days 1-8 and 15-20.
for (int i = 0; i < 25; i++)
{
    bool isChef = i < 8 || (i >= 14 && i < 20);
    SeedAttendance(dates[i], AliceId, "EatingIn", isChef);
}
// Alice not eating in on days 26-28.
for (int i = 25; i < 28; i++)
    SeedAttendance(dates[i], AliceId, "NotEatingIn", false);

// Bob: eating in on days 1-20, not eating in 21-30. Chef on days 3-6, 9-14, 22-24.
for (int i = 0; i < 20; i++)
{
    bool isChef = (i >= 2 && i < 6) || (i >= 8 && i < 14);
    SeedAttendance(dates[i], BobId, "EatingIn", isChef);
}
for (int i = 20; i < 30; i++)
{
    bool isChef = i >= 21 && i < 24;
    SeedAttendance(dates[i], BobId, "NotEatingIn", isChef);
}

Console.WriteLine("Seeded AttendanceRecords (Alice: 14 chef days, Bob: 13 chef days)");

// ---------------------------------------------------------------------------------------------------------------------
// Public dishes. Three other households publish dishes that the test household does not have (so "Load more" shows on
// the public dishes page), and the test household holds a public "Lasagne" with two differing versions in other households
// (so the Compare flow shows the variant picker). Fixed IDs and fixed dates keep every run identical.
// ---------------------------------------------------------------------------------------------------------------------

// Builds a fixed GUID from a group number and a sequence number.
Guid MakeGuid(int group, long number) => Guid.Parse($"00000000-0000-0000-{group:D4}-{number:D12}");

// Builds a fixed GUID from a text, used for the ingredient and instruction rows of a dish.
Guid MakeChildGuid(Guid dishId, string kind, int index) =>
    new Guid(MD5.HashData(Encoding.UTF8.GetBytes($"{dishId}:{kind}:{index}")));

var recipeSummariesClient = new TableClient(ConnectionString, "RecipeSummaries");
recipeSummariesClient.CreateIfNotExists();
var ingredientsClient = new TableClient(ConnectionString, "Ingredients");
ingredientsClient.CreateIfNotExists();
var instructionsClient = new TableClient(ConnectionString, "CookingInstructions");
instructionsClient.CreateIfNotExists();
var familiesClient = new TableClient(ConnectionString, "PublicDishFamilies");
familiesClient.CreateIfNotExists();
var variantsClient = new TableClient(ConnectionString, "PublicDishVariants");
variantsClient.CreateIfNotExists();

// The other households: index 1 to 3. Index 0 is the test household.
var otherHouseholds = new[]
{
    (Name: "Seed household Alpha", Password: "alpha-seed-pass", HousemateName: "Noor", Color: "#43A047"),
    (Name: "Seed household Beta", Password: "beta-seed-pass", HousemateName: "Jesse", Color: "#8E24AA"),
    (Name: "Seed household Gamma", Password: "gamma-seed-pass", HousemateName: "Robin", Color: "#FB8C00"),
};

Guid SeedHouseholdId(int index) => index == 0 ? Guid.Parse(HouseholdId) : MakeGuid(1, index);

for (var index = 1; index <= otherHouseholds.Length; index++)
{
    var other = otherHouseholds[index - 1];
    var existing = householdsClient.GetEntityIfExists<TableEntity>("households", SeedHouseholdId(index).ToString());

    // The hash is only computed when the stored hash does not verify, so a re-run changes nothing.
    var storedHash = existing.HasValue ? existing.Value!.GetString("PasswordHash") : null;
    var passwordHash = storedHash is not null && BCrypt.Net.BCrypt.Verify(other.Password, storedHash)
        ? storedHash
        : BCrypt.Net.BCrypt.HashPassword(other.Password, 11);

    householdsClient.UpsertEntity(new TableEntity("households", SeedHouseholdId(index).ToString())
    {
        ["Name"] = other.Name,
        ["PasswordHash"] = passwordHash
    });
    housematesClient.UpsertEntity(new TableEntity(SeedHouseholdId(index).ToString(), MakeGuid(2, index).ToString())
    {
        ["Name"] = other.HousemateName,
        ["Color"] = other.Color,
        ["IsDeleted"] = false
    });
    Console.WriteLine($"Upserted household: {other.Name} (password: {other.Password})");
}

// The seed data: a recipe, one holder of a dish, and a dish family.
var noRecipe = (SeedRecipe?)null;

SeedRecipe Recipe(string summary, int minutes, int servings, (double Amount, UnitOfMeasurement Unit, string Name)[] ingredients, string[] steps) =>
    new(summary, minutes, servings, ingredients, steps);

var families = new List<SeedFamily>();

// Lasagne: the test household holds the first version, Alpha and Beta hold different ones.
families.Add(new SeedFamily(
    "Lasagne",
    new DateTimeOffset(2026, 1, 2, 12, 0, 0, TimeSpan.Zero),
    [
        new SeedHolder(0, Recipe(
            "Layers of pasta with a rich meat sauce and creamy béchamel.", 75, 6,
            [
                (250, UnitOfMeasurement.G, "Lasagne sheets"),
                (500, UnitOfMeasurement.G, "Minced beef"),
                (400, UnitOfMeasurement.G, "Chopped tomatoes"),
                (500, UnitOfMeasurement.Ml, "Béchamel sauce"),
                (100, UnitOfMeasurement.G, "Grated cheese"),
            ],
            [
                "Fry the minced beef and add the tomatoes. Simmer for 20 minutes.",
                "Layer the sheets, the meat sauce and the béchamel in a baking dish.",
                "Sprinkle the cheese on top and bake for 40 minutes at 180 degrees."]), 0),
        new SeedHolder(1, Recipe(
            "A vegetarian lasagne with spinach and ricotta.", 60, 4,
            [
                (250, UnitOfMeasurement.G, "Lasagne sheets"),
                (400, UnitOfMeasurement.G, "Spinach"),
                (250, UnitOfMeasurement.G, "Ricotta"),
                (400, UnitOfMeasurement.G, "Chopped tomatoes"),
                (100, UnitOfMeasurement.G, "Mozzarella"),
            ],
            [
                "Wilt the spinach and mix it with the ricotta.",
                "Layer the sheets, the spinach mixture and the tomatoes in a baking dish.",
                "Cover with mozzarella and bake for 35 minutes at 190 degrees."]), 10),
        new SeedHolder(2, Recipe(
            "Quick weeknight lasagne with ready-made sauce.", 45, 4,
            [
                (250, UnitOfMeasurement.G, "Lasagne sheets"),
                (500, UnitOfMeasurement.G, "Minced beef"),
                (1, UnitOfMeasurement.Can, "Pasta sauce"),
                (150, UnitOfMeasurement.G, "Grated cheese"),
            ],
            [
                "Brown the minced beef and stir in the pasta sauce.",
                "Layer the sheets and the sauce, finish with cheese and bake for 30 minutes."]), 20),
    ]));

// Curry: three households with the same version, so one group with three households.
families.Add(new SeedFamily(
    "Chicken curry",
    new DateTimeOffset(2026, 1, 20, 12, 0, 0, TimeSpan.Zero),
    CurryHolders()));

SeedHolder[] CurryHolders()
{
    var recipe = Recipe(
        "A mild curry with chicken and coconut milk.", 40, 4,
        [
            (500, UnitOfMeasurement.G, "Chicken thigh"),
            (2, UnitOfMeasurement.Tbsp, "Curry paste"),
            (400, UnitOfMeasurement.Ml, "Coconut milk"),
        ],
        ["Fry the chicken with the curry paste.", "Add the coconut milk and simmer for 20 minutes."]);
    return [new SeedHolder(1, recipe, 0), new SeedHolder(2, recipe, 1), new SeedHolder(3, recipe, 2)];
}

// Two households, same version.
families.Add(new SeedFamily("Tomato soup", new DateTimeOffset(2026, 1, 21, 12, 0, 0, TimeSpan.Zero),
    [
        new SeedHolder(2, noRecipe, 0),
        new SeedHolder(3, noRecipe, 1),
    ]));

// Two households, same version with a recipe.
families.Add(new SeedFamily("Lentil dahl", new DateTimeOffset(2026, 1, 22, 12, 0, 0, TimeSpan.Zero),
    LentilHolders()));

SeedHolder[] LentilHolders()
{
    var recipe = Recipe(
        "Red lentils with turmeric and ginger, served with rice.", 30, 4,
        [
            (300, UnitOfMeasurement.G, "Red lentils"),
            (1, UnitOfMeasurement.Tsp, "Turmeric"),
            (1, UnitOfMeasurement.Piece, "Onion"),
        ],
        ["Fry the onion with the turmeric.", "Add the lentils and water and simmer for 20 minutes."]);
    return [new SeedHolder(1, recipe, 0), new SeedHolder(3, recipe, 3)];
}

// Two households, two versions.
families.Add(new SeedFamily("Pancakes", new DateTimeOffset(2026, 1, 23, 12, 0, 0, TimeSpan.Zero),
    [
        new SeedHolder(1, Recipe("Thin Dutch pancakes.", 25, 4,
            [(250, UnitOfMeasurement.G, "Flour"), (500, UnitOfMeasurement.Ml, "Milk"), (2, UnitOfMeasurement.Piece, "Egg")],
            ["Whisk the batter.", "Bake thin pancakes in a hot pan."]), 0),
        new SeedHolder(2, Recipe("Thick American style pancakes.", 20, 4,
            [(250, UnitOfMeasurement.G, "Flour"), (300, UnitOfMeasurement.Ml, "Buttermilk"), (1, UnitOfMeasurement.Piece, "Egg"), (2, UnitOfMeasurement.Tsp, "Baking powder")],
            ["Mix the batter and let it rest.", "Bake small thick pancakes."]), 5),
    ]));

// Two households, no recipe.
families.Add(new SeedFamily("Burrito bowls", new DateTimeOffset(2026, 1, 24, 12, 0, 0, TimeSpan.Zero),
    [
        new SeedHolder(1, noRecipe, 0),
        new SeedHolder(3, noRecipe, 2),
    ]));

// Single holders: dishes of one household, some with a recipe.
var singles = new (string Name, int Household, SeedRecipe? Recipe)[]
{
    ("Chili sin carne", 1, Recipe("A hearty bean stew with smoked paprika.", 30, 4,
        [(2, UnitOfMeasurement.Can, "Kidney beans"), (1, UnitOfMeasurement.Can, "Chopped tomatoes"), (2, UnitOfMeasurement.Tsp, "Smoked paprika")],
        ["Fry the pepper.", "Add the beans, tomatoes and paprika and simmer for 20 minutes."])),
    ("Pad thai", 2, noRecipe),
    ("Shakshuka", 3, Recipe("Eggs poached in a spiced tomato sauce.", 25, 2,
        [(1, UnitOfMeasurement.Can, "Chopped tomatoes"), (4, UnitOfMeasurement.Piece, "Egg"), (1, UnitOfMeasurement.Tsp, "Cumin")],
        ["Simmer the tomatoes with the cumin.", "Make four hollows, add the eggs and cover until set."])),
    ("Falafel wraps", 1, noRecipe),
    ("Greek salad", 2, noRecipe),
    ("Mushroom risotto", 3, Recipe("Creamy risotto with mixed mushrooms.", 45, 4,
        [(300, UnitOfMeasurement.G, "Risotto rice"), (250, UnitOfMeasurement.G, "Mushrooms"), (1, UnitOfMeasurement.L, "Vegetable stock")],
        ["Fry the mushrooms.", "Add the rice and stir in the stock a ladle at a time."])),
    ("Fish tacos", 1, noRecipe),
    ("Vegetable stir-fry", 2, noRecipe),
    ("Beef stroganoff", 3, noRecipe),
    ("Sweet potato curry", 1, Recipe("A creamy curry with sweet potato and chickpeas.", 35, 4,
        [(2, UnitOfMeasurement.Piece, "Sweet potato"), (1, UnitOfMeasurement.Can, "Chickpeas"), (400, UnitOfMeasurement.Ml, "Coconut milk")],
        ["Cook the sweet potato in the coconut milk.", "Add the chickpeas and simmer for 10 minutes."])),
    ("Caesar salad", 2, noRecipe),
    ("Ratatouille", 3, noRecipe),
    ("Quiche Lorraine", 1, noRecipe),
    ("Teriyaki salmon", 2, Recipe("Salmon glazed with teriyaki sauce.", 20, 2,
        [(2, UnitOfMeasurement.Piece, "Salmon fillet"), (3, UnitOfMeasurement.Tbsp, "Teriyaki sauce")],
        ["Fry the salmon.", "Add the teriyaki sauce and let it glaze."])),
    ("Gnocchi with sage butter", 3, noRecipe),
    ("Minestrone", 1, noRecipe),
    ("Moussaka", 2, noRecipe),
    ("Pea soup", 3, noRecipe),
    ("Spring rolls", 1, noRecipe),
    ("Couscous with vegetables", 2, noRecipe),
    ("Stuffed peppers", 3, noRecipe),
};

for (var index = 0; index < singles.Length; index++)
{
    var single = singles[index];
    families.Add(new SeedFamily(
        single.Name,
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero).AddDays(index),
        [new SeedHolder(single.Household, single.Recipe, 0)]));
}

// Writes the dishes, the recipes and the index rows of every family.
var variantCount = 0;

for (var familyIndex = 0; familyIndex < families.Count; familyIndex++)
{
    var family = families[familyIndex];
    var familyId = MakeGuid(4, familyIndex + 1);
    var originDishId = SeedDishId(family.Holders[0].Household, familyIndex);
    var variants = new List<PublicDishVariant>();

    foreach (var holder in family.Holders)
    {
        var householdGuid = SeedHouseholdId(holder.Household);
        var dishId = SeedDishId(holder.Household, familyIndex);
        var joinedAt = family.JoinedAt.AddDays(holder.JoinedDaysAfterOrigin);
        var isOrigin = holder == family.Holders[0];

        var dish = new TableEntity(householdGuid.ToString(), dishId.ToString())
        {
            ["Description"] = family.Name,
            ["IsDeleted"] = false,
            ["IsPublic"] = true,
            ["DishFamilyId"] = familyId,
            ["DishFamilyJoinedAt"] = joinedAt
        };
        if (!isOrigin)
            dish["CopiedFromDishId"] = originDishId;
        savedDishesClient.UpsertEntity(dish);

        var recipe = holder.Recipe;
        if (recipe is not null)
        {
            recipeSummariesClient.UpsertEntity(new TableEntity(householdGuid.ToString(), dishId.ToString())
            {
                ["Summary"] = recipe.Summary,
                ["CookingDurationMinutes"] = recipe.Minutes,
                ["Servings"] = recipe.Servings
            });

            for (var i = 0; i < recipe.Ingredients.Length; i++)
            {
                var ingredient = recipe.Ingredients[i];
                ingredientsClient.UpsertEntity(new TableEntity(householdGuid.ToString(), $"{dishId}_{MakeChildGuid(dishId, "ingredient", i)}")
                {
                    ["Amount"] = ingredient.Amount,
                    ["Unit"] = ingredient.Unit.ToString(),
                    ["Name"] = ingredient.Name,
                    ["SortOrder"] = i
                });
            }

            for (var i = 0; i < recipe.Steps.Length; i++)
            {
                instructionsClient.UpsertEntity(new TableEntity(householdGuid.ToString(), $"{dishId}_{MakeChildGuid(dishId, "instruction", i)}")
                {
                    ["Text"] = recipe.Steps[i],
                    ["SortOrder"] = i
                });
            }
        }

        // The same content the real DishContentLoader reads, hashed with the real hasher.
        var content = new DishContent(
            family.Name,
            recipe?.Summary,
            recipe?.Minutes,
            recipe?.Servings,
            recipe?.Ingredients.Select(x => new DishContentIngredient(x.Amount, x.Unit, x.Name)).ToList() ?? [],
            recipe?.Steps.ToList() ?? []);
        var hash = DishContentHasher.Compute(content);

        // The fixed change moment equals the join moment, as after a copy in the real app.
        var variant = new PublicDishVariant(familyId, householdGuid, dishId, family.Name, hash, joinedAt, joinedAt);
        variants.Add(variant);
        variantsClient.UpsertEntity(new TableEntity(familyId.ToString(), $"{householdGuid}_{dishId}")
        {
            ["Description"] = variant.Description,
            ["ContentHash"] = variant.ContentHash,
            ["ChangedAt"] = variant.ChangedAt,
            ["FamilyJoinedAt"] = variant.FamilyJoinedAt
        });
        variantCount++;
    }

    // The family row as the real PublicDishIndexUpdater recomputes it.
    var groups = VariantGrouper.Group(variants);
    familiesClient.UpsertEntity(new TableEntity("families", familyId.ToString())
    {
        ["Description"] = groups[0].Description,
        ["HouseholdCount"] = variants.Select(x => x.HouseholdId).Distinct().Count(),
        ["LastChangedAt"] = variants.Max(x => x.ChangedAt)
    });
}

// The Lasagne of the test household has a fixed ID, all other dishes follow the household and family index.
Guid SeedDishId(int householdIndex, int familyIndex) =>
    householdIndex == 0 ? Guid.Parse("00000000-0000-0000-0000-000000000013") : MakeGuid(3, householdIndex * 1000L + familyIndex);

Console.WriteLine($"Seeded public dishes: {families.Count} families, {variantCount} public versions (Lasagne of the test household is public).");

Console.WriteLine();
Console.WriteLine("Done. Login with password: happie");
Console.WriteLine("Other households (publish dishes): alpha-seed-pass, beta-seed-pass, gamma-seed-pass");

// One version of a dish in a household. JoinedDaysAfterOrigin is the number of days after the first holder joined the family.
record SeedHolder(int Household, SeedRecipe? Recipe, int JoinedDaysAfterOrigin);

// The recipe content of a dish.
record SeedRecipe(string Summary, int Minutes, int Servings, (double Amount, UnitOfMeasurement Unit, string Name)[] Ingredients, string[] Steps);

// A dish family with the households that hold a public version.
record SeedFamily(string Name, DateTimeOffset JoinedAt, SeedHolder[] Holders);
