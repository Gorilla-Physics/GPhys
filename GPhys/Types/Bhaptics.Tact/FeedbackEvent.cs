namespace Bhaptics.Tact;

public class FeedbackEvent
{
	public delegate void StatusReceivedEvent(PlayerResponse feedback);

	public delegate void ConnectionEvent(bool isConnected);
}
