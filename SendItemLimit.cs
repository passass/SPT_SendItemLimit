using System.Reflection;
using System.Security.Principal;
using FikaServer.API;
using FikaServer.Controllers;
using FikaServer.Models.Fika.SendItem;
using FikaServer.Models.Fika.WebSocket.Notifications;
using FikaServer.WebSockets;
using Spectre.Console;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Ws;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Utils;
using Range = SemanticVersioning.Range;

namespace SendItemLimit;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.passass.senditemlimit";
    public string Name { get; init; } = "SendItemLimit";
    public string Author { get; init; } = "Passass";
    public List<string>? Contributors { get; init; } = [];
    public SemanticVersioning.Version Version { get; init; } = new(typeof(ModMetadata).Assembly.GetName().Version?.ToString(3));
    public Range SptVersion { get; init; } = new("~4.1.6");
    public string? Url { get; init; } = "";
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, Range>? ModDependencies { get; init; } = new()
    {
    };
    public bool? IsBundleMod { get; init; } = false;
    public string? License { get; init; } = "MIT";
    public bool HasPrepatcher { get; init; } = false;
}

public sealed record Svc(
    ISptLogger<MainSendItemLimit> Logger,
    EventOutputHolder EventOutputHolder,
    SaveServer SaveServer,
    ItemHelper ItemHelper,
    NotificationWebSocket NotificationWebSocket,
    NotificationSendHelper NotificationSendHelper,
    LocaleService localeService,
    HttpResponseUtil HttpResponseUtil);

[Injectable(TypePriority = OnLoadOrder.PostLoad + 4)]
public class MainSendItemLimit(
    ISptLogger<MainSendItemLimit> logger,
    EventOutputHolder eventOutputHolder,
    SaveServer saveServer,
    ItemHelper itemHelper,
    NotificationWebSocket notificationWebSocket,
    NotificationSendHelper notificationSendHelper,
    LocaleService localeService,
    HttpResponseUtil httpResponseUtil
) : IOnLoad
{
    public static MainSendItemLimit? Instance;
    public Svc Services { get; } = new(
        logger, eventOutputHolder, saveServer, itemHelper,
        notificationWebSocket, notificationSendHelper, localeService, httpResponseUtil);
    public MailHistoryReader? mailHistoryReader;
    public int SendItemMaxLimit = 50;
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        Instance = this;
        mailHistoryReader = new();


        var controller = new SendItemControllerOverride();
        controller.Enable();


        return Task.CompletedTask;
    }
}

public sealed class SendItemControllerOverride: AbstractPatch
{

    protected override MethodBase GetTargetMethod()
    {
        return typeof(FikaServer.Controllers.SendItemController).GetMethod("SendItem")!;
    }

    [PatchPrefix]
    public static bool Prefix(
        SendItemRequestData body,
        MongoId sessionId,
        ref ValueTask<ItemEventRouterResponse> __result
    )
    {
        var instance = MainSendItemLimit.Instance;
        if (instance is null || body.Target is null) return true;
        
        var output = instance.Services.EventOutputHolder.GetOutput(sessionId);
        MongoId receiverProfileId = body.Target;

        List<string> templates = [];

        var thisMessageItemsSize = instance.mailHistoryReader?.GetAllItemsSizeFromMessage(body, sessionId);
        var allMessagesItemsSize = instance.mailHistoryReader?.GetAllItemsSizeFromAllMessages(
            sessionId,
            receiverProfileId
        );
        var totalOccupiedSlots = thisMessageItemsSize + allMessagesItemsSize;
        var limit = instance.SendItemMaxLimit;



        if (totalOccupiedSlots > limit)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await instance.Services.NotificationSendHelper.SendMessageAsync(
                        sessionId,
                        new SendMessageNotification(
                            $"Send item limit exceeded!\n" +
                            $"Over by: {totalOccupiedSlots - limit} slots")
                        {
                            EventType = NotificationEventType.tournamentWarning,
                            EventIdentifier = new()
                        });
                }
                catch (Exception ex)
                {
                    instance.Services.Logger.Error("error");
                }
            });

            return false;
        }

        return true;
    }


    // SendItemLimit.cs
    //[PatchPostfix]
    //public static void Postfix(SendItemRequestData body, MongoId sessionId)
    //{
    //}
}