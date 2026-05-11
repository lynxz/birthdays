# Birthdays & Events Reminder

A .NET console application that reminds you of upcoming birthdays and events within the next 14 days.

## How it works

Run the program and it will print any birthdays or events occurring within the next two weeks, including yesterday's (in case you missed them). For birthdays it also shows the age the person is turning.

## Configuration

`appsettings.json` points to the data file:

```json
{
  "dataFilePath": "data.json"
}
```

## data.json structure

```json
{
  "birthdays": [
    { "name": "Alice Johansson", "date": "1990-05-10" }
  ],
  "events": [
    { "name": "Team Dinner", "date": "2026-05-12" },
    { "name": "Weekly Standup", "date": "2026-04-29", "recurrenceIntervalDays": 7 }
  ]
}
```

| Field | Description |
|---|---|
| `birthdays[].name` | Person's name |
| `birthdays[].date` | Birth date in `YYYY-MM-DD` format (year is used to calculate age) |
| `events[].name` | Event name |
| `events[].date` | Event date in `YYYY-MM-DD` format |
| `events[].recurrenceIntervalDays` | *(optional)* Repeat interval in days. Omit for one-time events. |

## Usage

### Show upcoming birthdays and events

```bash
birthdays
```

Prints all birthdays and events within the next 14 days (including yesterday).

### Add a birthday

```bash
birthdays add birthday <name> <birthdate>
```

| Argument | Description |
|---|---|
| `<name>` | Full name of the person |
| `<birthdate>` | Date of birth in `YYYY-MM-DD` format |

**Example:**
```bash
birthdays add birthday "Alice Johansson" 1990-05-10
```

### Add an event

```bash
birthdays add event <name> <date> [--recurring|-r <days>]
```

| Argument / Option | Description |
|---|---|
| `<name>` | Name of the event |
| `<date>` | Event date in `YYYY-MM-DD` format |
| `--recurring <days>` / `-r <days>` | *(optional)* Repeat the event every `<days>` days |

**Examples:**
```bash
# One-time event
birthdays add event "Team Dinner" 2026-05-12

# Recurring event (every 7 days)
birthdays add event "Weekly Standup" 2026-05-07 --recurring 7
birthdays add event "Weekly Standup" 2026-05-07 -r 7
```

### Show all birthdays and events

```bash
birthdays all
```

Lists every birthday and event stored in the data file. Recurring events include their interval.

### Remove a birthday

```bash
birthdays remove birthday <name>
```

Removes the birthday entry whose name matches (case-insensitive).

**Example:**
```bash
birthdays remove birthday "Alice Johansson"
```

### Remove an event

```bash
birthdays remove event <name>
```

Removes the event entry whose name matches (case-insensitive).

**Example:**
```bash
birthdays remove event "Team Dinner"
```

### Purge past one-time events

```bash
birthdays purge
```

Removes all non-recurring events whose date is in the past.

### Help

```bash
birthdays --help
birthdays all --help
birthdays add --help
birthdays add birthday --help
birthdays add event --help
birthdays remove --help
birthdays remove birthday --help
birthdays remove event --help
birthdays purge --help
```

## Building and running

```bash
dotnet run
```
