using Castaway.Sample.Models;

var entity = new ProductEntity
{
    Id = 1,
    Name = "Teapot",
    UnitPrice = 24.50m,
    Tags = "kitchen,ceramic",
    Supplier = new SupplierEntity { Name = "Clayworks" },
    Reviews = [new ReviewEntity { Stars = 5, Text = "Pours well." }],
};

var product = entity.ToProduct();
Console.WriteLine($"{product.Name} from {product.Supplier.Name}: {product.Price:0.00}, tags {string.Join(" + ", product.Tags)}, {product.Reviews.Count} review(s)");

var products = new[] { entity, entity }.ToProductList();
Console.WriteLine($"{products.Count} products mapped from an array.");

var back = product.ToProductEntity();
Console.WriteLine(back.Tags == entity.Tags && back.UnitPrice == entity.UnitPrice ? "Round trip ok." : "Round trip lost data.");

product.Name = "Teapot, large";
product.ToProductEntity(entity);
Console.WriteLine($"Entity updated in place: {entity.Name}.");

// With Entity Framework Core this would be db.Products: the query reads only the columns Product needs.
var cheap = new[] { entity }.AsQueryable().Where(e => e.UnitPrice < 30m).ProjectToProduct().ToList();
Console.WriteLine($"{cheap.Count} product(s) projected in the query.");
