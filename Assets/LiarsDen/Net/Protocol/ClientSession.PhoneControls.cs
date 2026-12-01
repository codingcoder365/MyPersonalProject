using System.Collections.Generic;

namespace LiarsDen.Net
{
    public sealed partial class ClientSession
    {
        public bool PhoneControlsEnabled { get; private set; }
        public bool IsPhoneHost { get; private set; }
        public string PhoneHostName { get; private set; } = "";
        public bool ShowQuickRules { get; private set; } = true;
        public bool BriefingActive { get; private set; }

        sealed class PhoneMetadata
        {
            public bool Enabled, Host, Briefing, Rules = true;
            public string Name = "";
        }
        static PhoneMetadata ReadPhoneMetadata(Dictionary<string, object> value)
        {
            var result = new PhoneMetadata {
                Enabled = value.ContainsKey("roomControls") && ViewReader.Boolean(value["roomControls"], "room controls"),
                Host = value.ContainsKey("phoneHost") && ViewReader.Boolean(value["phoneHost"], "phone host"),
                Name = value.ContainsKey("phoneHostName") ? ViewReader.Text(value["phoneHostName"], "phone host name", 80) : "",
                Rules = !value.ContainsKey("showRules") || ViewReader.Boolean(value["showRules"], "show rules"),
                Briefing = value.ContainsKey("briefing") && ViewReader.Boolean(value["briefing"], "briefing")
            };
            if (!result.Enabled && (result.Host || result.Briefing || result.Name.Length != 0) || result.Host && result.Name.Length == 0)
                throw ViewReader.Bad("phone room authority");
            return result;
        }
        void ApplyPhoneMetadata(PhoneMetadata value)
        {
            PhoneControlsEnabled = value.Enabled; IsPhoneHost = value.Host; PhoneHostName = value.Name;
            ShowQuickRules = value.Rules; BriefingActive = value.Briefing;
        }
        void ResetPhoneMetadata()
        {
            PhoneControlsEnabled = IsPhoneHost = BriefingActive = false;
            ShowQuickRules = true; PhoneHostName = "";
        }
    }
}
