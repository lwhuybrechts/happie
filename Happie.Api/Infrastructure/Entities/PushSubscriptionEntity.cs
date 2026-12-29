using System.Security.Cryptography;
using System.Text;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Domain;
using Happie.Shared.Domain;

namespace Happie.Api.Infrastructure.Entities;

/// <summary>Azure Table Storage entity representing a VAPID Web Push subscription for a housemate.</summary>
public class PushSubscriptionEntity : MyTableEntity
{
    /// <summary>Parameterless constructor required for Azure Table Storage deserialization.</summary>
    public PushSubscriptionEntity() { }

    /// <summary>Initializes a new instance keyed by the household and the hash of the endpoint.</summary>
    public PushSubscriptionEntity(Guid householdId, Guid personId, string endpoint)
    {
        PartitionKey = householdId.ToString();
        RowKey = ComputeRowKey(endpoint);
        PersonId = personId.ToString();
    }

    /// <summary>The owner of the device subscription. Empty on legacy rows, whose row key is the person id.</summary>
    public string PersonId { get; set; } = string.Empty;

    /// <summary>The push service endpoint URL.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>The P-256 DH public key for payload encryption.</summary>
    public string P256dhKey { get; set; } = string.Empty;

    /// <summary>The authentication secret for payload encryption.</summary>
    public string AuthKey { get; set; } = string.Empty;

    /// <summary>The housemate's preferred locale for server-side message rendering.</summary>
    public Locale Locale { get; set; }

    /// <summary>Computes the row key for an endpoint: the lowercase hex SHA-256 hash of its UTF-8 bytes.</summary>
    public static string ComputeRowKey(string endpoint) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint))).ToLowerInvariant();
}
