namespace TaskbarClockWidget.Devices;

/// <param name="Data">Ответ целиком; null — ответа нет.</param>
/// <param name="Error">Код ошибки HID++ или причина, почему ответа нет.</param>
public readonly record struct HidppReply(byte[]? Data, string? Error);
