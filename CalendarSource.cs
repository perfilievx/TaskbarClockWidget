using System.Security.Cryptography;
using System.Text;

namespace TaskbarClockWidget;

public sealed class CalendarSource
{
    private Uri? link;
    private bool isLinkRead;

    // Файл настроек могли править вручную: null вместо текста не должен ронять программу.
    public string Name { get; init => field = value ?? ""; } = "";

    /// <summary>Цвет точек и полосок, например «#4285F4».</summary>
    public string Color { get; init => field = value ?? ""; } = "";

    public bool IsShown { get; set; } = true;

    /// <summary>По ссылке виден весь календарь, поэтому она зашифрована: прочитать её может только этот пользователь на этом компьютере.</summary>
    public string EncryptedLink { get; init => field = value ?? ""; } = "";

    public static string Encrypt(Uri link) =>
        Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(link.AbsoluteUri), null, DataProtectionScope.CurrentUser));

    /// <summary>Ссылка или null, если файл настроек перенесли с другого компьютера.</summary>
    public Uri? GetLink()
    {
        // Расшифровка не мгновенная, а спрашивают ссылку на каждую строку списка событий.
        if (!this.isLinkRead)
        {
            this.link = this.Decrypt();
            this.isLinkRead = true;
        }

        return this.link;
    }

    private Uri? Decrypt()
    {
        try
        {
            return new(Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(this.EncryptedLink), null, DataProtectionScope.CurrentUser)));
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
