using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-038: the structured emergency contact (name, relationship, E.164 phone) and the contact's consent.
/// - Elders who sign up themselves must give one and tick the consent box (Sumit's decision 3).
/// - For a parent managed by a family member it is optional and defaults to that family member, whose consent is
///   recorded at that moment (they are the contact and are the one ticking).
/// - Consent belongs to exactly the contact it was given for: changing the name, relationship or phone without ticking
///   again clears it ("Not confirmed yet").
/// </summary>
public static class EmergencyContactRules
{
    public const string MissingMessage = "Please add an emergency contact: their name, how they are related to you, and their phone number";
    public const string ConsentMessage = "Please tick the box to confirm your emergency contact knows they are listed and agrees";

    public static bool IsEmpty(EmergencyContactRequest? r) =>
        r is null || (string.IsNullOrWhiteSpace(r.Name) && r.Relation is null && string.IsNullOrWhiteSpace(r.Phone));

    /// <summary>Validates and stores the contact on the elder. Throws a 400 BookingException with a plain message.</summary>
    public static void Apply(User elder, EmergencyContactRequest? r, int byUserId, DateTime now, bool requireConsent = false)
    {
        if (IsEmpty(r) || string.IsNullOrWhiteSpace(r!.Name) || r.Relation is null || string.IsNullOrWhiteSpace(r.Phone))
            throw new BookingException(MissingMessage);
        if (!Enum.IsDefined(r.Relation.Value)) throw new BookingException("Please choose how they are related");
        var name = r.Name.Trim();
        if (name.Length is < 2 or > 100) throw new BookingException("Please enter the emergency contact's name (2 to 100 letters)");
        var phone = PhoneRules.TryNormalize(r.Phone, elder.Country, out var e164)
            ? e164 : throw new BookingException("Emergency contact's phone: " + PhoneRules.MessageFor(elder.Country));
        if (requireConsent && !r.Consent) throw new BookingException(ConsentMessage);

        var same = name == elder.EmergencyContactName && r.Relation == elder.EmergencyContactRelation && phone == elder.EmergencyContactPhone;
        (elder.EmergencyContactName, elder.EmergencyContactRelation, elder.EmergencyContactPhone) = (name, r.Relation, phone);
        if (!r.Consent) ClearConsent(elder);
        else if (!same || elder.EmergencyContactConsentAt is null)
            (elder.EmergencyContactConsentAt, elder.EmergencyContactConsentByUserId, elder.EmergencyContactConsentVersion) = (now, byUserId, ConsentTexts.Version);
        // else: the same contact was already confirmed — keep the original record (time, who, text version)
    }

    public const string FamilyPhoneUnusableMessage =
        "Your own phone number isn't in a form we can use yet. Please enter the emergency contact's name, relationship and phone instead.";

    /// <summary>
    /// The managing family member as the contact; they are the one agreeing, so consent is recorded now.
    /// CR-038 review: their phone goes through the same rules first. An old number that can't be read is never copied:
    /// returns false and changes nothing, so the family enters the contact themselves.
    /// </summary>
    public static bool DefaultToFamily(User elder, User family, DateTime now)
    {
        if (!PhoneRules.TryNormalize(family.Phone, family.Country, out var phone)) return false;
        var unchanged = elder.EmergencyContactRelation == EmergencyRelation.Family && elder.EmergencyContactPhone == phone
                        && elder.EmergencyContactName == family.FullName && elder.EmergencyContactConsentAt is not null;
        (elder.EmergencyContactName, elder.EmergencyContactRelation, elder.EmergencyContactPhone) = (family.FullName, EmergencyRelation.Family, phone);
        if (!unchanged)
            (elder.EmergencyContactConsentAt, elder.EmergencyContactConsentByUserId, elder.EmergencyContactConsentVersion) = (now, family.Id, ConsentTexts.Version);
        return true;
    }

    private static void ClearConsent(User u) =>
        (u.EmergencyContactConsentAt, u.EmergencyContactConsentByUserId, u.EmergencyContactConsentVersion) = (null, null, null);

    public static bool HasStructured(User u) => u.EmergencyContactPhone.Length > 0;

    /// <summary>What every existing screen shows: "Ravi (son) +91 90000 99099", or the old free text if there is no structured contact.</summary>
    public static string Display(User u) => HasStructured(u)
        ? $"{u.EmergencyContactName} ({RelationWord(u.EmergencyContactRelation)}) {PhoneRules.Format(u.EmergencyContactPhone)}"
        : u.EmergencyContact;

    public static string RelationWord(EmergencyRelation? r) => r switch
    {
        EmergencyRelation.Son => "son", EmergencyRelation.Daughter => "daughter", EmergencyRelation.Spouse => "husband or wife",
        EmergencyRelation.Sibling => "brother or sister", EmergencyRelation.Friend => "friend", EmergencyRelation.Neighbour => "neighbour",
        EmergencyRelation.Family => "family", _ => "other",
    };

    public static EmergencyContactDto? ToDto(User u) => HasStructured(u)
        ? new EmergencyContactDto(u.EmergencyContactName, u.EmergencyContactRelation?.ToString(), u.EmergencyContactPhone,
            u.EmergencyContactConsentAt, u.EmergencyContactConsentAt is null ? null : u.EmergencyContactConsentByUserId == u.Id ? "Elder" : "Family",
            u.EmergencyContactConsentVersion)
        : null;
}
