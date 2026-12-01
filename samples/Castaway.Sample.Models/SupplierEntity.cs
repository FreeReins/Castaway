
namespace Castaway.Sample.Models
{
    [MapsTo(typeof(Supplier))]
    public class SupplierEntity
    {
        public string Name { get; set; }
    }
}
