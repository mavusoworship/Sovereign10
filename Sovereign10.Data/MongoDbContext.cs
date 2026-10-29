using MongoDB.Bson;
using MongoDB.Driver;

namespace Sovereign10.Data;

public class MongoDbContext
{
    public IMongoClient Client { get; }
    public IMongoDatabase Database { get; }

    public MongoDbContext(MongoDbSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
            throw new InvalidOperationException(
                "MongoDb:ConnectionString is missing. Add it to User Secrets.");

        Client = new MongoClient(settings.ConnectionString);
        Database = Client.GetDatabase(settings.DatabaseName);
    }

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
