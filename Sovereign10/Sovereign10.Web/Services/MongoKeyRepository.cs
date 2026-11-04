using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Sovereign10.Data;

namespace Sovereign10.Web.Services;

public sealed class MongoKeyRepository : IXmlRepository
{
    public const string CollectionName = "dataProtectionKeys";

    private readonly IMongoCollection<KeyDocument> _keys;

    public MongoKeyRepository(MongoDbContext context)
    {
        _keys = context.Database.GetCollection<KeyDocument>(CollectionName);
    }

    public IReadOnlyCollection<XElement> GetAllElements() =>
        _keys.Find(FilterDefinition<KeyDocument>.Empty).ToList()
            .Select(k => XElement.Parse(k.Xml))
            .ToList();

    public void StoreElement(XElement element, string friendlyName)
    {
        var id = string.IsNullOrWhiteSpace(friendlyName) ? Guid.NewGuid().ToString("N") : friendlyName;
        _keys.ReplaceOne(k => k.Id == id,
            new KeyDocument { Id = id, Xml = element.ToString(SaveOptions.DisableFormatting), CreatedAtUtc = DateTime.UtcNow },
            new ReplaceOptions { IsUpsert = true });
    }

    public sealed class KeyDocument
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("xml")]
        public string Xml { get; set; } = string.Empty;

        [BsonElement("createdAt")]
        public DateTime CreatedAtUtc { get; set; }
    }
}
