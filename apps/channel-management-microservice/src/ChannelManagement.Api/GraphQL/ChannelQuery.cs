using ChannelManagement.Api.Models;
using ChannelManagement.Api.Services;

[QueryType]
public static class ChannelQuery
{
    public static async Task<List<Channels>> GetChannelByIdAsync(Guid channelId, [Service("channelService")] ChannelService channelService)
    {
        List<Channels> channels = new List<Channels>();
        var channel = await channelService.GetChannelByIdAsync(channelId);
        if (channel != null)
        {
            channels = new List<Channels> { channel };
        }
        return channels;
    }
}