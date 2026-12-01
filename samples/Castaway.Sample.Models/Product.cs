using System.Collections.Generic;

namespace Castaway.Sample.Models
{
    /// <summary>A product as the API shows it.</summary>
    public class Product
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public decimal Price { get; set; }

        public IReadOnlyList<string> Tags { get; set; }

        public Supplier Supplier { get; set; }

        public IReadOnlyList<Review> Reviews { get; set; }
    }
}
