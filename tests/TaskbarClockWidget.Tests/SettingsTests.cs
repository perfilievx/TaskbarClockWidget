using System.IO;
using NUnit.Framework;

namespace TaskbarClockWidget.Tests;

[TestFixture]
public class SettingsTests
{
    [Test]
    public void Load_NoFile_ReturnsDefaultsWithLocalZone()
    {
        var settings = Settings.Load(TestFolder.NewFile(".json"));

        Assert.Multiple(() =>
        {
            Assert.That(settings.Zones.Select(zone => zone.Id), Is.EqualTo(new[] { TimeZoneInfo.Local.Id }));
            Assert.That(settings.Calendars, Is.Empty);
            Assert.That(settings.ShowClocks, Is.True);
            Assert.That(settings.ShowNextEvent, Is.True);
            Assert.That(settings.ShowDevices, Is.False);
        });
    }

    [Test]
    public void Save_ChangedSettings_AreReadBack()
    {
        var file = TestFolder.NewFile(".json");
        var settings = Settings.Load(file);
        settings.Theme = Theme.Dark;
        settings.ShowDevices = true;
        settings.ShowClocks = false;
        settings.Zones.Add(new() { Id = "UTC", Name = "Гринвич", IsShown = false });
        settings.Calendars.Add(new() { Name = "Work", Color = "#4285F4", EncryptedLink = "abc" });
        settings.DeviceModes["mouse"] = DeviceMode.Always;

        settings.Save();
        var loaded = Settings.Load(file);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Theme, Is.EqualTo(Theme.Dark));
            Assert.That(loaded.ShowDevices, Is.True);
            Assert.That(loaded.ShowClocks, Is.False);
            Assert.That(loaded.Zones.Select(zone => (zone.Id, zone.Name, zone.IsShown)), Does.Contain(("UTC", "Гринвич", false)));
            Assert.That(loaded.Calendars.Select(source => (source.Name, source.Color, source.EncryptedLink)), Is.EqualTo(new[] { ("Work", "#4285F4", "abc") }));
            Assert.That(loaded.GetMode("mouse"), Is.EqualTo(DeviceMode.Always));
            Assert.That(File.Exists(file + ".tmp"), Is.False);
        });
    }

    [Test]
    public void Save_Always_RaisesChanged()
    {
        var settings = Settings.Load(TestFolder.NewFile(".json"));
        var raised = 0;
        settings.Changed += () => raised++;

        settings.Save();

        Assert.That(raised, Is.EqualTo(1));
    }

    [Test]
    public void Load_BrokenFile_ReturnsDefaultsAndKeepsCopy()
    {
        var file = TestFolder.NewFile(".json");
        File.WriteAllText(file, "{ \"Calendars\": [ { \"Name\": \"Work\" ");

        var settings = Settings.Load(file);
        settings.Save();

        Assert.Multiple(() =>
        {
            Assert.That(settings.Calendars, Is.Empty);
            Assert.That(File.ReadAllText(file + ".broken"), Does.Contain("Work"));
        });
    }

    [Test]
    public void Load_NewestFileIsBroken_TakesOlderReadableOne()
    {
        var (older, newer) = (TestFolder.NewFile(".json"), TestFolder.NewFile(".json"));
        File.WriteAllText(older, "{ \"Theme\": \"Dark\" }");
        File.WriteAllText(newer, "{ broken");
        File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddMinutes(-5));

        var settings = Settings.Load(newer, older);

        Assert.That(settings.Theme, Is.EqualTo(Theme.Dark));
    }

    [Test]
    public void Load_ZoneUnknownToWindows_IsDropped()
    {
        var file = TestFolder.NewFile(".json");
        File.WriteAllText(file, "{ \"Zones\": [ { \"Id\": \"No Such Zone\", \"Name\": \"x\" }, { \"Id\": \"UTC\", \"Name\": \"Гринвич\" } ] }");

        var settings = Settings.Load(file);

        Assert.That(settings.Zones.Select(zone => zone.Id), Is.EqualTo(new[] { "UTC" }));
    }

    [Test]
    public void Load_NullInsteadOfLists_ReturnsEmptyLists()
    {
        var file = TestFolder.NewFile(".json");
        File.WriteAllText(file, "{ \"Zones\": null, \"Calendars\": null, \"DeviceModes\": null }");

        var settings = Settings.Load(file);

        Assert.Multiple(() =>
        {
            Assert.That(settings.Zones.Select(zone => zone.Id), Is.EqualTo(new[] { TimeZoneInfo.Local.Id }));
            Assert.That(settings.Calendars, Is.Empty);
            Assert.That(settings.GetMode("mouse"), Is.EqualTo(DeviceMode.WhenConnected));
        });
    }

    [Test]
    public void Load_NullInsteadOfItemsAndTexts_DropsItemsAndReadsTextsAsEmpty()
    {
        var file = TestFolder.NewFile(".json");
        File.WriteAllText(file, "{ \"Zones\": [ null, { \"Id\": null, \"Name\": \"x\" }, { \"Id\": \"UTC\", \"Name\": null } ], \"Calendars\": [ null, { \"Name\": null, \"Color\": null, \"EncryptedLink\": null } ] }");

        var settings = Settings.Load(file);

        Assert.Multiple(() =>
        {
            Assert.That(settings.Zones.Select(zone => (zone.Id, zone.Name)), Is.EqualTo(new[] { ("UTC", "") }));
            Assert.That(settings.Calendars.Select(source => (source.Name, source.Color, source.EncryptedLink)), Is.EqualTo(new[] { ("", "", "") }));
            Assert.That(settings.Calendars[0].GetLink(), Is.Null);
        });
    }
}
