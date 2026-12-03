using ChannelManagement.Api.Models;
using ChannelManagement.Api.Services;

namespace ChannelManagement.Api.GraphQL;


public class ChannelQuery
{
    public async Task<Channels> GetChannelByIdAsync(Guid channelId, [Service("channelService")] ChannelService channelService)
    {

        var channel = await channelService.GetChannelByIdAsync(channelId);

        if (channel != null)
            return channel;
        throw new InvalidOperationException("Channel not found");
    }

    public async Task<List<Channels>> GetChannelsAsync([Service("channelService")] ChannelService channelService)
    {
        return await channelService.GetChannelsAsync();
    }
}