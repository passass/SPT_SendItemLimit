using System.Net;
using FikaServer.Models.Fika.SendItem;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;

namespace SendItemLimit;

public sealed record Message
(
    string MessageText,
    MessageItems Items,
    SptProfile Receiver
);

public class MailHistoryReader
{
    private const string GiftMessagePrefix = "You have received a gift from";
    public List<Item> GetItemsFromSendItemRequestData(SendItemRequestData body, MongoId senderId)
    {
        var instance = MainSendItemLimit.Instance;
        if (instance is null) return [];
        if (body.ItemIds is null) return [];

        var senderProfile = instance.Services.SaveServer.GetProfile(senderId);
        var senderItems = senderProfile.CharacterData?.PmcData?.Inventory?.Items ?? [];
        var itemsToSend = body.ItemIds
            .SelectMany(id => senderItems.GetItemWithChildren(id))
            .Distinct()
            .ToList();

        return itemsToSend;
    }

    public int GetAllItemsSizeFromMessage(SendItemRequestData body, MongoId sessionId)
    {
        var instance = MainSendItemLimit.Instance;
        if (instance is null) return 0;

        int SizeSummary = 0;
        List<Item> items = instance.mailHistoryReader?.GetItemsFromSendItemRequestData(body, sessionId) ?? [];
        foreach (MongoId itemId in body.ItemIds ?? [])
        {
            var itemWithChildren = items.GetItemWithChildren(itemId).ToList();
            var itemSize = instance.Services.ItemHelper.GetItemSize(itemWithChildren, itemId);
            if (itemSize is null) continue;

            SizeSummary += itemSize.Width * itemSize.Height;
        }
        return SizeSummary;
    }

    public int GetAllItemsSizeFromMessage(Message message)
    {
        var instance = MainSendItemLimit.Instance;
        if (instance is null) return 0;

        var items = message.Items.Data ?? [];
        if (items.Count == 0) return 0;

        var itemIds = items.Select(i => i.Id).ToHashSet();

        foreach (var it in items)
        {
            var parentInSet = it.ParentId is not null && itemIds.Contains(it.ParentId);
            //instance.Services.Logger.Warning(
            //    $"id={it.Id} tpl={it.Template} parent={it.ParentId?.ToString() ?? "null"} parentInSet={parentInSet}");
        }

        int SizeSummary = 0;

        foreach (var rootItem in items)
        {
            if (rootItem.ParentId is not null && itemIds.Contains(rootItem.ParentId))
                continue;

            var itemSize = instance.Services.ItemHelper.GetItemSize(items, rootItem.Id);
            if (itemSize is null)
            {
                //instance.Services.Logger.Warning(
                //    $"GetItemSize=null for root {rootItem.Id} tpl={rootItem.Template}");
                continue;
            }

            //instance.Services.Logger.Warning(
            //    $"root {rootItem.Id} tpl={rootItem.Template} size={itemSize.Width}x{itemSize.Height}");

            SizeSummary += itemSize.Width * itemSize.Height;
        }

        return SizeSummary;
    }

    public int GetAllItemsSizeFromAllMessages(MongoId senderProfileId, MongoId receiverProfileId)
    {
        var instance = MainSendItemLimit.Instance;
        if (instance is null) return 0;


        int result = 0;
        var messages = GetGiftItemsInMessages(
            senderProfileId,
            receiverProfileId
        );


        foreach (var message in messages)
        {
            result += GetAllItemsSizeFromMessage(message);
        }

        return result;
    }

    public List<Message> GetGiftItemsInMessages(MongoId senderProfileId, MongoId receiverProfileId)
    {
        var instance = MainSendItemLimit.Instance;
        if (instance is null) return [];

        var result = new List<Message>();
        var receiverProfile = instance.Services.SaveServer.GetProfile(receiverProfileId);
        var senderProfile = instance.Services.SaveServer.GetProfile(senderProfileId);
        if (receiverProfile?.DialogueRecords == null)
            return result;

        foreach (var dialog in receiverProfile.DialogueRecords.Values)
        {
            if (dialog.Messages == null) continue;

            foreach (var message in dialog.Messages)
            {
                if (message.Text == null ||
                    !message.Text.StartsWith($"{GiftMessagePrefix} {senderProfile.ProfileInfo?.Username}", StringComparison.Ordinal))
                {
                    continue;
                }

                if (message.RewardCollected == true)
                    continue;

                if (
                    message.Items is not null
                    && message.Items.Data is not null 
                    && message.Items.Data.Count > 0
                )
                {
                    result.Add(new(
                        MessageText: message.Text,
                        Items: message.Items,
                        Receiver: receiverProfile
                    ));
                }
            }
        }
        return result;
    }
}