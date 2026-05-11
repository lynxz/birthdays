using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Serialization;

const string configFileName = "appsettings.json";
const int reminderWindowDays = 14;

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
};

string ResolveDataPath()
{
    var configPath = Path.Combine(AppContext.BaseDirectory, configFileName);
    if (!File.Exists(configPath))
        throw new FileNotFoundException($"Config file not found: {configPath}");

    var config = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(configPath), jsonOptions);
    if (string.IsNullOrWhiteSpace(config?.DataFilePath))
        throw new InvalidOperationException("'dataFilePath' is not set in the config file.");

    return Path.IsPathRooted(config.DataFilePath)
        ? config.DataFilePath
        : Path.Combine(AppContext.BaseDirectory, config.DataFilePath);
}

BirthdayData LoadData(string dataPath)
{
    if (!File.Exists(dataPath))
        throw new FileNotFoundException($"Data file not found: {dataPath}");

    return JsonSerializer.Deserialize<BirthdayData>(File.ReadAllText(dataPath), jsonOptions)
        ?? throw new InvalidOperationException("Failed to parse data file.");
}

void SaveData(BirthdayData data, string dataPath)
{
    File.WriteAllText(dataPath, JsonSerializer.Serialize(data, jsonOptions));
}

int PrintUpcoming()
{
    string dataPath;
    BirthdayData data;
    try
    {
        dataPath = ResolveDataPath();
        data = LoadData(dataPath);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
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

    Console.WriteLine();
    return 0;
}

int PrintAll()
{
    string dataPath;
    BirthdayData data;
    try
    {
        dataPath = ResolveDataPath();
        data = LoadData(dataPath);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        return 1;
    }

    if (data.Birthdays.Count == 0)
    {
        Console.WriteLine("No birthdays.");
    }
    else
    {
        Console.WriteLine("Birthdays:");
        foreach (var b in data.Birthdays)
            Console.WriteLine($"  {b.Name} ({b.Date})");
    }

    Console.WriteLine();

    if (data.Events.Count == 0)
    {
        Console.WriteLine("No events.");
    }
    else
    {
        Console.WriteLine("Events:");
        foreach (var e in data.Events)
        {
            var suffix = e.RecurrenceIntervalDays is int r && r > 0
                ? $", every {r} days"
                : string.Empty;
            Console.WriteLine($"  {e.Name} ({e.Date}{suffix})");
        }
    }

    Console.WriteLine();
    return 0;
}

// Root command: no arguments → print upcoming
var rootCommand = new RootCommand("Birthday and event reminder tool.");
rootCommand.SetAction(_ => Environment.Exit(PrintUpcoming()));

// all
var allCommand = new Command("all", "Show all birthdays and events.");
rootCommand.Add(allCommand);
allCommand.SetAction(_ => Environment.Exit(PrintAll()));

// add
var addCommand = new Command("add", "Add a birthday or event.");
rootCommand.Add(addCommand);

// add birthday <name> <birthdate>
var birthdayNameArg = new Argument<string>("name") { Description = "Full name of the person." };
var birthdayDateArg = new Argument<string>("birthdate") { Description = "Date of birth in YYYY-MM-DD format." };
var addBirthdayCommand = new Command("birthday", "Add a birthday entry.")
{
    birthdayNameArg,
    birthdayDateArg
};
addBirthdayCommand.SetAction(parseResult =>
{
    var name = parseResult.GetValue(birthdayNameArg)!;
    var birthdate = parseResult.GetValue(birthdayDateArg)!;

    if (!DateOnly.TryParseExact(birthdate, "yyyy-MM-dd", out _))
    {
        Console.Error.WriteLine($"Invalid date '{birthdate}'. Expected format: YYYY-MM-DD.");
        Environment.Exit(1);
        return;
    }

    string dataPath;
    BirthdayData data;
    try
    {
        dataPath = ResolveDataPath();
        data = LoadData(dataPath);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        Environment.Exit(1);
        return;
    }

    data.Birthdays.Add(new BirthdayEntry { Name = name, Date = birthdate });
    SaveData(data, dataPath);
    Console.WriteLine($"Added birthday: {name} ({birthdate})");
});
addCommand.Add(addBirthdayCommand);

// add event <name> <date> [--recurring|-r <days>]
var eventNameArg = new Argument<string>("name") { Description = "Name of the event." };
var eventDateArg = new Argument<string>("date") { Description = "Event date in YYYY-MM-DD format." };
var recurringOption = new Option<int?>("--recurring", new[] { "-r" }) { Description = "Recurrence interval in days." };
var addEventCommand = new Command("event", "Add an event entry.")
{
    eventNameArg,
    eventDateArg,
    recurringOption
};
addEventCommand.SetAction(parseResult =>
{
    var name = parseResult.GetValue(eventNameArg)!;
    var date = parseResult.GetValue(eventDateArg)!;
    var recurring = parseResult.GetValue(recurringOption);

    if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", out _))
    {
        Console.Error.WriteLine($"Invalid date '{date}'. Expected format: YYYY-MM-DD.");
        Environment.Exit(1);
        return;
    }

    if (recurring is int days && days <= 0)
    {
        Console.Error.WriteLine("Recurrence interval must be a positive number of days.");
        Environment.Exit(1);
        return;
    }

    string dataPath;
    BirthdayData data;
    try
    {
        dataPath = ResolveDataPath();
        data = LoadData(dataPath);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        Environment.Exit(1);
        return;
    }

    data.Events.Add(new EventEntry { Name = name, Date = date, RecurrenceIntervalDays = recurring });
    SaveData(data, dataPath);
    Console.WriteLine(recurring is int r
        ? $"Added recurring event: {name} ({date}, every {r} days)"
        : $"Added event: {name} ({date})");
});
addCommand.Add(addEventCommand);

// remove
var removeCommand = new Command("remove", "Remove a birthday or event.");
rootCommand.Add(removeCommand);

// remove birthday <name>
var removeBirthdayNameArg = new Argument<string>("name") { Description = "Full name of the person." };
var removeBirthdayCommand = new Command("birthday", "Remove a birthday entry.")
{
    removeBirthdayNameArg
};
removeBirthdayCommand.SetAction(parseResult =>
{
    var name = parseResult.GetValue(removeBirthdayNameArg)!;

    string dataPath;
    BirthdayData data;
    try
    {
        dataPath = ResolveDataPath();
        data = LoadData(dataPath);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        Environment.Exit(1);
        return;
    }

    var entry = data.Birthdays.FirstOrDefault(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    if (entry is null)
    {
        Console.Error.WriteLine($"No birthday found for '{name}'.");
        Environment.Exit(1);
        return;
    }

    data.Birthdays.Remove(entry);
    SaveData(data, dataPath);
    Console.WriteLine($"Removed birthday: {entry.Name}");
});
removeCommand.Add(removeBirthdayCommand);

// remove event <name>
var removeEventNameArg = new Argument<string>("name") { Description = "Name of the event." };
var removeEventCommand = new Command("event", "Remove an event entry.")
{
    removeEventNameArg
};
removeEventCommand.SetAction(parseResult =>
{
    var name = parseResult.GetValue(removeEventNameArg)!;

    string dataPath;
    BirthdayData data;
    try
    {
        dataPath = ResolveDataPath();
        data = LoadData(dataPath);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        Environment.Exit(1);
        return;
    }

    var entry = data.Events.FirstOrDefault(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    if (entry is null)
    {
        Console.Error.WriteLine($"No event found with name '{name}'.");
        Environment.Exit(1);
        return;
    }

    data.Events.Remove(entry);
    SaveData(data, dataPath);
    Console.WriteLine($"Removed event: {entry.Name}");
});
removeCommand.Add(removeEventCommand);

// purge
var purgeCommand = new Command("purge", "Remove all past non-recurring events.");
rootCommand.Add(purgeCommand);
purgeCommand.SetAction(_ =>
{
    string dataPath;
    BirthdayData data;
    try
    {
        dataPath = ResolveDataPath();
        data = LoadData(dataPath);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        Environment.Exit(1);
        return;
    }

    var today = DateOnly.FromDateTime(DateTime.Today);
    var toRemove = data.Events
        .Where(e => e.RecurrenceIntervalDays is null or <= 0
            && DateOnly.TryParse(e.Date, out var d) && d < today)
        .ToList();

    if (toRemove.Count == 0)
    {
        Console.WriteLine("No past non-recurring events to remove.");
        return;
    }

    foreach (var e in toRemove)
    {
        data.Events.Remove(e);
        Console.WriteLine($"Removed event: {e.Name} ({e.Date})");
    }

    SaveData(data, dataPath);
    Console.WriteLine($"Purged {toRemove.Count} event(s).");
});

return await rootCommand.Parse(args).InvokeAsync();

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

