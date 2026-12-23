# watbrak

*"Wat brak er?"* is Dutch for "what broke?". watbrak translates error messages into plain language: one sentence that says what is wrong, a comparison that sticks, and what to do next. In Dutch or English.

## Why

I made this CLI because I noticed that I sometimes didn't even bother to read an error, and just asked AI to fix it. watbrak is meant to stop you from mindlessly asking AI everything: it helps you learn what errors mean and how to handle them yourself.

## Example

```console
$ npm run dev 2>&1 | watbrak --taal en
Error: listen EADDRINUSE: address already in use :::3000

Port 3000 is already in use by another program.
Often your app is still running in another terminal window.
Compare it to: You want to park, but there is already a car in that spot.

1. See which program uses the port
   lsof -i :3000
2. Stop that program, or start your app on another port
```

No AI and no network calls: your logs stay on your machine. watbrak only prints suggestions. It never runs them.

## Install

Get the file for your system from the [latest release](https://github.com/renzooo1/watbrak/releases/latest), unpack it and put the executable in a folder on your `PATH`. You don't need .NET.

| System | File |
| --- | --- |
| macOS (Apple silicon) | `watbrak-osx-arm64.tar.gz` |
| Linux (x64) | `watbrak-linux-x64.tar.gz` |
| Windows (x64) | `watbrak-win-x64.zip` |

The executables are not signed, so macOS or Windows can warn you the first time. On macOS you can allow it with `xattr -d com.apple.quarantine watbrak`.

## Build it yourself

You need the .NET 10 SDK. Pick `osx-arm64`, `linux-x64` or `win-x64`:

```console
dotnet publish src/Watbrak -c Release -r osx-arm64 -o artifacts
```

The result is one executable, `artifacts/watbrak`, that runs without .NET installed. Put it in a folder on your `PATH`.

## Usage

```console
npm run dev 2>&1 | watbrak          # full explanation
npm run dev 2>&1 | watbrak --kort   # only the sentence and the first step
watbrak --taal en build.log         # from a file, in English
watbrak --json build.log            # separate fields, for scripts
watbrak --rules ./my-rules build.log
```

Use `2>&1`, because most tools write errors to stderr. Without `--taal`, watbrak follows `LC_ALL`, `LC_MESSAGES` or `LANG`, then the language of your system, and otherwise uses English.

| Exit code | Meaning |
| --- | --- |
| 0 | At least one error recognised |
| 1 | No error recognised |
| 2 | watbrak could not run, for example because the file is missing |

## GitHub Action

watbrak can explain a failed build on the summary page of the run:

```yaml
- name: Test
  shell: bash
  run: npm test 2>&1 | tee build.log

- name: Explain what broke
  if: failure()
  uses: renzooo1/watbrak@main
  with:
    log: build.log
    taal: en
```

Keep `shell: bash`. Without it, `tee` hides the error and the step passes. The output `explained` is `true` when watbrak recognised an error.

## How it behaves

- **Unknown error:** it says so and shows the line that looks the most important. It doesn't guess.
- **Several errors:** the first one is explained, because the rest is often a result of it. The others are counted. `--json` lists them all.
- **Programs that keep running:** piped output is passed through. The explanation follows as soon as the output pauses after an error.
- **Strange text in a log:** a value with special characters is quoted in a command. If that isn't safe, you fill it in yourself.

## Rules

Each rule is a small YAML file with a text per language, so adding one takes no code:

```yaml
id: port-in-use
match: 'EADDRINUSE.*:(?<port>\d+)'
en:
  say: 'Port {port} is already in use by another program.'
  why: 'Often your app is still running in another terminal window.'
  like: 'You want to park, but there is already a car in that spot.'
  do:
    - text: 'See which program uses the port'
      run: 'lsof -i :{port}'
    - text: 'Stop that program, or start your app on another port'
```

- `match` is a .NET regular expression that is tested against one line at a time. Lookarounds and backreferences are not supported.
- `{port}` is filled with the named group `(?<port>...)`.
- A step has a `text`, and optionally a command in `run` and a warning in `warn`.

Writing rules:

- The first sentence says what is wrong, without an error code.
- Explain what it means, don't translate word for word.
- Write "often" or "probably" when the log doesn't prove it.
- The comparison is about something from daily life and fits the cause.
- Start each step with what it achieves, then give the command.
- Add a warning to everything that deletes or can break something.

The built-in rules are in [`rules/`](rules) and are compiled into the executable. Every built-in rule needs all languages, a log with the same name in `tests/Watbrak.Tests/logs/` and a line in `BuiltInRuleTests.cs`.

To use your own rules without rebuilding, pass their folder with `--rules`. A rule with the same `id` replaces the built-in one.

To add a language, add a file to [`languages/`](languages) and a text to every rule.

## Stack

C# and .NET, published as a single executable for macOS, Linux and Windows.

## Roadmap

- [x] Read from stdin and from a file
- [x] Rule engine with named groups
- [x] First 20 rules: Node, .NET, Docker, Git
- [x] A test log for every rule
- [x] `--json` output for scripts
- [x] Dutch and English output
- [x] Downloads for macOS, Linux and Windows

## License

[MIT](LICENSE). The components inside the executable are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
