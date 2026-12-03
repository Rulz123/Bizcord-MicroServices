using ChannelManagement.Api.Models;
using ChannelManagement.Api.Services;

namespace ChannelManagement.Api.GraphQL;

public class ChannelMutation
{
    public static async Task<Channels> CreateChannel(CreateChannelRequest input, [Service("channelService")] ChannelService channelService)
    {
        return await channelService.CreateChannelAsync(input);
    }
}