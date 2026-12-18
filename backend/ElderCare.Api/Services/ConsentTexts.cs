namespace ElderCare.Api.Services;

/// <summary>
/// CR-038: the consent sentences shown next to the tick boxes (PM's draft, Sumit's decision 2: used for the demo and pilot;
/// a lawyer reviews them before real users). The version id is stored with every consent record, so a reviewed v2
/// can be rolled out later and we can tell who agreed to which text.
/// </summary>
public static class ConsentTexts
{
    public const string Version = "v1-2026-12";
    public const string EmergencyContact =
        "I confirm this person knows I've listed them and agrees to receive messages about my care (for example if I press SOS or miss a daily check-in).";
    public const string FamilyMessages = "I agree to receive messages about my parent's care.";
}
