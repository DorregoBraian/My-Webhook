namespace My_Webhook.DTOs
{
    // Sección "Telegram". El token y el chat ID se guardan en user-secrets, no en appsettings.json.
    public class TelegramOptions
    {
        public string BotToken { get; set; } = string.Empty;
        public string ChatId { get; set; } = string.Empty;
    }
}
