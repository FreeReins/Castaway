using System.Collections.Generic;

namespace Castaway.Sample.Models
{
    /// <summary>A product as it's stored.</summary>
    [MapsTo(typeof(Product))]
    public class ProductEntity
    {
        public int Id { get; set; }

        public string Name { get; set; }

        [MapFrom(nameof(Product.Price))]
        public decimal UnitPrice { get; set; }

        [MapWith(typeof(SampleConverters), nameof(SampleConverters.SplitTags), nameof(SampleConverters.JoinTags))]
        public string Tags { get; set; }

        public SupplierEntity Supplier { get; set; }

        public List<ReviewEntity> Reviews { get; set; }

        [MapIgnore]
        public byte[] RowVersion { get; set; }
    }
}
