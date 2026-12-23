
namespace Castaway.Sample.Models
{
    [MapsTo(typeof(Review))]
    public class ReviewEntity
    {
        public int Stars { get; set; }

        public string Text { get; set; }
    }
}
