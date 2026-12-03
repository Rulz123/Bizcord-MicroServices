using ChannelManagement.Api.Models;
using ChannelManagement.Api.Services;

namespace ChannelManagement.Api.GraphQL;


public class ChannelMutation
{
    public async Task<Channels> CreateChannel(CreateChannelRequest input, [Service("channelService")] ChannelService channelService)
    {
        return await channelService.CreateChannelAsync(input);
    }
    public async Task<bool> UpdateChannel(Guid channelId, UpdateChannelRequest input, [Service("channelService")] ChannelService channelService)
    {
        return await channelService.UpdateChannelAsync(channelId, input);
    }
    public async Task<bool> DeleteChannel(Guid channelId, [Service("channelService")] ChannelService channelService)
    {
        return await channelService.DeleteChannelAsync(channelId);
    }
}