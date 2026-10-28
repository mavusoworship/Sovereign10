using MongoDB.Bson.Serialization.Attributes;

namespace Sovereign10.Data.Countries;


internal sealed class CountryDocument
{
    [BsonId] 
    public string Name { get; set; } = string.Empty;

    [BsonElement("population")]
    public long Population { get; set; }

    [BsonElement("soldiers")] 
    public int Soldiers { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAt { get; set; }
}
