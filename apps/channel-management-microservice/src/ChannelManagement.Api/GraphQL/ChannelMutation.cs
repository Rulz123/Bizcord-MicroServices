using ChannelManagement.Api.Models;
using ChannelManagement.Api.Services;

public class ChannelMutation
{
    public static async Task<Channels> CreateChannel(CreateChannelRequest input, [Service("channelService")] ChannelService channelService)
    {
        return await channelService.CreateChannelAsync(input);
    }
}