namespace Flowgear.Samples.AcmeCrm;

/// <summary>
/// The contact field Upsert Contacts uses to decide whether a contact already exists.
/// </summary>
public enum ContactMatchField
{
    /// <summary>Match on the <c>email</c> field.</summary>
    Email,

    /// <summary>Match on the <c>external_id</c> field, the contact's ID in another system.</summary>
    ExternalId
}
