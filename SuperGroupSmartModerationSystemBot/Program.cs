
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

var BOT_TOKEN = "8650725294:AAEtiw21G2iTf7TEC8ADd0uWKQ_g1eAySF4";
var ADMIN_LOG_GROUP_ID = -1001234567890L; // admin log group
var bot = new TelegramBotClient(BOT_TOKEN);

var userWarnings = new Dictionary<long, int>();
var groupMessageCount = new Dictionary<long, int>();
var groupUsers = new HashSet<long>();
var lastMessages = new Dictionary<long, Message>();

using var cts = new CancellationTokenSource();

bot.StartReceiving(
    HandleUpdateAsync,
    HandleErrorAsync,
    new ReceiverOptions { AllowedUpdates = Array.Empty<UpdateType>() },
    cts.Token
);

Console.WriteLine("Smart Moderator Bot ishga tushdi.");
Console.ReadLine();
cts.Cancel();

async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken ct)
{
    if (update.Message is { } msg)
        await HandleMessage(bot, msg, ct);
    else if (update.CallbackQuery is { } cb)
        await HandleCallback(bot, cb, ct);
}

async Task HandleMessage(ITelegramBotClient bot, Message msg, CancellationToken ct)
{
    var chat = msg.Chat;
    var chatId = chat.Id;
    var text = msg.Text ?? "";
    var userName = msg.From?.Username ?? msg.From?.FirstName ?? "Unknown";
    var isPrivate = chat.Type == ChatType.Private;
    var isSuperGroup = chat.Type == ChatType.Supergroup || chat.Type == ChatType.Group;

    if (isPrivate)
    {
        if (text == "/start")
        {
            await bot.SendMessage(
                chatId,
                "🤖 Welcome to Smart Moderator Bot\n\n📌 Commands:\n/help\n/rules\n/panel",
                cancellationToken: ct);
            return;
        }

        await bot.SendMessage(
            chatId,
            "⚠️ Bu bot faqat SuperGroup uchun ishlaydi.",
            cancellationToken: ct);
        return;
    }

    if (isSuperGroup)
    {
        groupUsers.Add(msg.From?.Id ?? 0);
        groupMessageCount[chatId] = groupMessageCount.TryGetValue(chatId, out var c) ? c + 1 : 1;

        Console.WriteLine($"[GROUP] {chat.Title} | User: {userName} | Message: {text}");

        if (text == "/start")
        {
            await bot.SendMessage(
                chatId,
                "🤖 Welcome to Smart Moderator Bot\n\n📌 Commands:\n/rules\n/help\n/panel",
                cancellationToken: ct);
            return;
        }

        if (text == "/rules")
        {
            await bot.SendMessage(
                chatId,
                "📜 Group Rules:\n❌ Spam taqiqlangan\n❌ Reklama taqiqlangan\n❌ Link tashlash mumkin emas",
                cancellationToken: ct);
            return;
        }

        if (text == "/help")
        {
            await bot.SendMessage(
                chatId,
                "🆘 Help:\n/panel - admin panel\n/id - group id olish\n/rules - qoidalar",
                cancellationToken: ct);
            return;
        }

        if (text == "/id")
        {
            await bot.SendMessage(
                chatId,
                $"📌 Group ID: {chatId}",
                cancellationToken: ct);
            return;
        }

        if (text == "/panel")
        {
            var panelKb = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🚫 Ban User", "ban_user"),
                    InlineKeyboardButton.WithCallbackData("🗑 Delete Message", "delete_msg")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📊 Stats", "stats")
                }
            });

            await bot.SendMessage(
                chatId,
                "🛠 Admin Panel",
                replyMarkup: panelKb,
                cancellationToken: ct);
            return;
        }

        if (msg.ForwardFrom != null || msg.ForwardFromChat != null)
        {
            await bot.DeleteMessage(chatId, msg.MessageId, ct);
            await bot.SendMessage(
                chatId,
                "🚫 Forward message taqiqlangan",
                cancellationToken: ct);
            return;
        }

        if (IsSpam(text))
        {
            await bot.DeleteMessage(chatId, msg.MessageId, ct);
            await bot.SendMessage(
                chatId,
                "❌ Spam aniqlandi va message o'chirildi",
                cancellationToken: ct);
            return;
        }

        try
        {
            await bot.CopyMessage(
                ADMIN_LOG_GROUP_ID,
                chatId,
                msg.MessageId,
                cancellationToken: ct);

            await bot.SendMessage(
                ADMIN_LOG_GROUP_ID,
                $"👉 Admin log\n👤 User: {userName}\n💬 Message: {text}\n📍 Group: {chat.Title}",
                cancellationToken: ct);
        }
        catch
        {
        }

        lastMessages[chatId] = msg;

        if (msg.NewChatMembers?.Any() == true)
        {
            foreach (var newUser in msg.NewChatMembers)
            {
                var uname = !string.IsNullOrWhiteSpace(newUser.Username)
                    ? $"@{newUser.Username}"
                    : newUser.FirstName;

                await bot.SendMessage(
                    chatId,
                    $"👋 Welcome {uname}\n⚠️ Please read rules",
                    cancellationToken: ct);
            }
        }
    }
}

async Task HandleCallback(ITelegramBotClient bot, CallbackQuery cb, CancellationToken ct)
{
    var chatId = cb.Message!.Chat.Id;
    var data = cb.Data ?? "";

    if (data == "ban_user")
    {
        await bot.AnswerCallbackQuery(cb.Id, "🚫 Ban User", cancellationToken: ct);
        await bot.SendMessage(chatId, "🚫 Ban User\nUser ban qilindi (fake logic)", cancellationToken: ct);
        return;
    }

    if (data == "delete_msg")
    {
        await bot.AnswerCallbackQuery(cb.Id, "🗑 Delete Message", cancellationToken: ct);
        if (lastMessages.TryGetValue(chatId, out var last))
        {
            await bot.DeleteMessage(chatId, last.MessageId, ct);
            await bot.SendMessage(chatId, "🗑 Oxirgi message o'chirildi", cancellationToken: ct);
        }
        else
        {
            await bot.SendMessage(chatId, "🗑 O'chirish uchun message topilmadi", cancellationToken: ct);
        }
        return;
    }

    if (data == "stats")
    {
        await bot.AnswerCallbackQuery(cb.Id, "📊 Stats", cancellationToken: ct);
        var users = groupUsers.Count;
        var messages = groupMessageCount.TryGetValue(chatId, out var c) ? c : 0;

        await bot.SendMessage(
            chatId,
            $"📊 Group Stats:\nUsers: {users}\nMessages: {messages}",
            cancellationToken: ct);
        return;
    }
}

bool IsSpam(string text)
{
    var t = text.ToLowerInvariant();
    return t.Contains("http") ||
           t.Contains("https") ||
           t.Contains("t.me") ||
           t.Contains("casino");
}

Task HandleErrorAsync(ITelegramBotClient bot, Exception ex, HandleErrorSource source, CancellationToken ct)
{
    Console.WriteLine(ex is ApiRequestException api
        ? $"Telegram API xatosi [{api.ErrorCode}]: {api.Message}"
        : ex.ToString());

    return Task.CompletedTask;
}