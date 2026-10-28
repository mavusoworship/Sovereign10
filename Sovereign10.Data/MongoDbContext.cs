using MongoDB.Bson;
using MongoDB.Driver;

namespace Sovereign10.Data;

public class MongoDbContext
{
    public IMongoDatabase Database { get; }

    public MongoDbContext(MongoDbSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
            throw new InvalidOperationException(
                "MongoDb:ConnectionString is missing. Add it to User Secrets.");

        var client = new MongoClient(settings.ConnectionString);
        Database = client.GetDatabase(settings.DatabaseName);
    }

    /// <summary>Sends a "ping" to the database. Returns whether it worked, and the error if not.</summary>
    public async Task<(bool Ok, string? Error)> PingAsync()
    {
        try
        {
            await Database.RunCommandAsync((Command<BsonDocument>)"{ ping: 1 }");
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }
}