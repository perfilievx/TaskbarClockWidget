using System.Security.Cryptography;
using System.Text;

namespace TaskbarClockWidget;

public sealed class CalendarSource
{
    public string Name { get; init; } = "";

    /// <summary>Цвет точек и полосок, например «#4285F4».</summary>
    public string Color { get; init; } = "";

    public bool IsShown { get; set; } = true;

    /// <summary>По ссылке виден весь календарь, поэтому она зашифрована: прочитать её может только этот пользователь на этом компьютере.</summary>
    public string EncryptedLink { get; init; } = "";

    public static string Encrypt(Uri link) =>
        Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(link.AbsoluteUri), null, DataProtectionScope.CurrentUser));

    /// <summary>Ссылка или null, если файл настроек перенесли с другого компьютера.</summary>
    public Uri? GetLink()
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
