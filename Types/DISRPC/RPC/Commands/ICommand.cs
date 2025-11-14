using GPhys.Types.DISRPC.DiscordRPC.RPC.Payload;

namespace GPhys.Types.DISRPC.DiscordRPC.RPC.Commands
{
    internal interface ICommand
    {
        IPayload PreparePayload(long nonce);
    }
}
