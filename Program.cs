using System.Text.Json;
using System.Text.Json.Serialization;

const string configFileName = "appsettings.json";
const int reminderWindowDays = 14;

var configPath = Path.Combine(AppContext.BaseDirectory, configFileName);
if (!File.Exists(configPath))
{
    Console.Error.WriteLine($"Config file not found: {configPath}");
    return 1;
}

var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
var config = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(configPath), jsonOptions);

if (string.IsNullOrWhiteSpace(config?.DataFilePath))
{
    Console.Error.WriteLine("'dataFilePath' is not set in the config file.");
    return 1;
}

var dataPath = Path.IsPathRooted(config.DataFilePath)
    ? config.DataFilePath
    : Path.Combine(AppContext.BaseDirectory, config.DataFilePath);

if (!File.Exists(dataPath))
{
    Console.Error.WriteLine($"Data file not found: {dataPath}");
    return 1;
}

var data = JsonSerializer.Deserialize<BirthdayData>(File.ReadAllText(dataPath), jsonOptions);
if (data is null)
{
    Console.Error.WriteLine("Failed to parse data file.");
    return 1;
}

var today = DateOnly.FromDateTime(DateTime.Today);
var cutoff = today.AddDays(reminderWindowDays);
bool anyReminders = false;

foreach (var birthday in data.Birthdays)
{
    if (!DateOnly.TryParse(birthday.Date, out var birthDate))
    {
        Console.Error.WriteLine($"Invalid date for '{birthday.Name}': {birthday.Date}");
        continue;
    }

    var thisYearBirthday = new DateOnly(today.Year, birthDate.Month, birthDate.Day);
    var yesterday = today.AddDays(-1);
    var nextBirthday = thisYearBirthday >= yesterday
        ? thisYearBirthday
        : new DateOnly(today.Year + 1, birthDate.Month, birthDate.Day);

    if (nextBirthday <= cutoff)
    {
        int daysUntil = nextBirthday.DayNumber - today.DayNumber;
        int age = nextBirthday.Year - birthDate.Year;
        string when = daysUntil switch
        {
            -1 => "yesterday",
            0 => "today",
            1 => "tomorrow",
            _ => $"in {daysUntil} days"
        };
        Console.WriteLine($"{birthday.Name} turns {age} {when} ({nextBirthday:MMMM d})");
        anyReminders = true;
    }
}

foreach (var ev in data.Events)
{
    if (!DateOnly.TryParse(ev.Date, out var eventDate))
    {
        Console.Error.WriteLine($"Invalid date for event '{ev.Name}': {ev.Date}");
        continue;
    }

    DateOnly? nearest = null;
    if (ev.RecurrenceIntervalDays is int interval && interval > 0)
    {
        // Advance from the base date in steps until we're within the window or past it
        var candidate = eventDate;
        while (candidate < today.AddDays(-1))
            candidate = candidate.AddDays(interval);
        if (candidate <= cutoff)
            nearest = candidate;
    }
    else if (eventDate >= today.AddDays(-1) && eventDate <= cutoff)
    {
        nearest = eventDate;
    }

    if (nearest is DateOnly nextEvent)
    {
        int daysUntil = nextEvent.DayNumber - today.DayNumber;
        string when = daysUntil switch
        {
            -1 => "yesterday",
            0 => "today",
            1 => "tomorrow",
            _ => $"in {daysUntil} days"
        };
        Console.WriteLine($"{ev.Name} {when} ({nextEvent:MMMM d})");
        anyReminders = true;
    }
}

if (!anyReminders)
    Console.WriteLine("No upcoming birthdays or events in the next two weeks.");

System.Console.WriteLine();

return 0;

class AppConfig
{
    [JsonPropertyName("dataFilePath")]
    public string DataFilePath { get; set; } = string.Empty;
}

class BirthdayEntry
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    public string Date { get; set; } = string.Empty;
}

class EventEntry
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    public string Date { get; set; } = string.Empty;

    [JsonPropertyName("recurrenceIntervalDays")]
    public int? RecurrenceIntervalDays { get; set; }
}

class BirthdayData
{
    [JsonPropertyName("birthdays")]
    public List<BirthdayEntry> Birthdays { get; set; } = [];

    [JsonPropertyName("events")]
    public List<EventEntry> Events { get; set; } = [];
}

