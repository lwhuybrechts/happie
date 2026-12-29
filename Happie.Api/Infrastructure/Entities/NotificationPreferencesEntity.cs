namespace Happie.Api.Infrastructure.Entities;

/// <summary>Azure Table Storage entity holding the push notification preferences of one person.</summary>
public class NotificationPreferencesEntity : MyTableEntity
{
    /// <summary>Parameterless constructor required for Azure Table Storage deserialization.</summary>
    public NotificationPreferencesEntity() { }

    /// <summary>Initializes a new instance keyed by the household and the person.</summary>
    public NotificationPreferencesEntity(Guid householdId, Guid personId)
    {
        PartitionKey = householdId.ToString();
        RowKey = personId.ToString();
    }

    /// <summary>Comma-separated integers of the disabled notification types, for example "1,3". Empty when nothing is disabled.</summary>
    public string DisabledTypes { get; set; } = string.Empty;

    /// <summary>Comma-separated integers of the automatic types that use the TodayAndFuture scope.</summary>
    public string FutureScopeTypes { get; set; } = string.Empty;
}
