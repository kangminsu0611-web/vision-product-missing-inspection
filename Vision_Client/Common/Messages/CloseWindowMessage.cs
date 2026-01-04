using CommunityToolkit.Mvvm.Messaging.Messages;

namespace Vision_Client.Common.Messages
{
    // Nullable bool: true = DialogResult = true, false = DialogResult = false, null = just close
    public class CloseWindowMessage : ValueChangedMessage<bool?>
    {
        public CloseWindowMessage(bool? dialogResult = null) : base(dialogResult) { }
    }
}
