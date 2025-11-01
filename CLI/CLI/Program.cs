using System;
using System.CommandLine;
using System.CommandLine.Invocation;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ShellProgressBar;

var langOption = new Option<string[]>(
    aliases: new[] { "--language", "-l" },
    description: "Programming language(s) to include in bundle")
{ IsRequired = true };

var outputOption = new Option<string>(
    aliases: new[] { "--output", "-o" },
    description: "Output file path or name")
{ IsRequired = true };

var noteOption = new Option<bool>(
    aliases: new[] { "--note", "-n" },
    description: "Include source file path as comment in bundle");

var sortOption = new Option<string>(
    aliases: new[] { "--sort", "-s" },
    description: "Sort order: 'name' or 'type'",
    getDefaultValue: () => "name");

var removeEmptyOption = new Option<bool>(
    aliases: new[] { "--remove-empty-lines", "-r" },
    description: "Remove empty lines from source code");

var authorOption = new Option<string>(
    aliases: new[] { "--author", "-a" },
    description: "Author name to include in bundle");

var bundleCommand = new Command("bundle", "Bundle multiple source files into one")
{
    langOption,
    outputOption,
    noteOption,
    sortOption,
    removeEmptyOption,
    authorOption
};

bundleCommand.SetHandler(async (
    string[] languages,
    string output,
    bool note,
    string sort,
    bool removeEmptyLines,
    string author) =>
{
    if (languages.Contains("all") && languages.Length > 1)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("❌ Error: cannot combine 'all' with other languages.");
        Console.ResetColor();
        return;
    }

    string baseDir = Directory.GetCurrentDirectory();

    var files = Directory.GetFiles(baseDir, "*.*", SearchOption.AllDirectories)
        .Where(f => !f.ToLower().Contains(@"\bin\") &&
                    !f.ToLower().Contains(@"\obj\") &&
                    !f.ToLower().Contains(@"\debug\") &&
                    !f.ToLower().Contains(@"\release\"))
        .Where(f => languages.Contains("all") ||
                    languages.Select(l => l.ToLower())
                             .Contains(Path.GetExtension(f).TrimStart('.').ToLower()));

    files = sort.ToLower() switch
    {
        "type" => files.OrderBy(f => Path.GetExtension(f)).ThenBy(f => f),
        _ => files.OrderBy(f => Path.GetFileName(f))
    };

    try
    {
        using var writer = new StreamWriter(output);
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"🔧 Starting bundle process for {files.Count()} files...");
        Console.ResetColor();

        if (!string.IsNullOrWhiteSpace(author))
            await writer.WriteLineAsync($"// Author: {author}");
        await writer.WriteLineAsync($"// Created at: {DateTime.Now}");
        await writer.WriteLineAsync();

        var totalFiles = files.Count();
        var options = new ProgressBarOptions
        {
            ForegroundColor = ConsoleColor.Cyan,
            BackgroundColor = ConsoleColor.DarkGray,
            ProgressCharacter = '─'
        };

        using var pbar = new ProgressBar(totalFiles, "Bundling files...", options);
        int processed = 0;

        foreach (var file in files)
        {
            processed++;
            pbar.Tick($"[{processed}/{totalFiles}] {Path.GetFileName(file)}");

            if (note)
                await writer.WriteLineAsync($"// Source: {Path.GetRelativePath(baseDir, file)}");

            var lines = await File.ReadAllLinesAsync(file);
            if (removeEmptyLines)
                lines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();

            foreach (var line in lines)
                await writer.WriteLineAsync(line);

            await writer.WriteLineAsync();
        }

        pbar.Tick(totalFiles, "✅ Completed successfully!");
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"✅ Bundle created successfully: {output}");
        Console.ResetColor();
    }
    catch (Exception ex)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"❌ Error writing bundle: {ex.Message}");
        Console.ResetColor();
    }

}, langOption, outputOption, noteOption, sortOption, removeEmptyOption, authorOption);


var createRspCommand = new Command("create-rsp", "Interactive creation of response file for bundle command");

createRspCommand.SetHandler(async () =>
{
    Console.WriteLine("🛠 Creating response file for bundle command...");

    string[] langs;
    while (true)
    {
        Console.Write("Languages (comma separated, or 'all'): ");
        var input = Console.ReadLine();
        langs = input?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                     .Select(s => s.Trim()).ToArray() ?? Array.Empty<string>();
        if (langs.Length > 0) break;
        Console.WriteLine("Please enter at least one language.");
    }

    Console.Write("Output file name or full path: ");
    var output = Console.ReadLine() ?? "bundle.txt";

    Console.Write("Include source note? (true/false): ");
    bool note = bool.TryParse(Console.ReadLine(), out var n) && n;

    Console.Write("Sort order (name/type): ");
    string sort = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(sort)) sort = "name";

    Console.Write("Remove empty lines? (true/false): ");
    bool removeEmpty = bool.TryParse(Console.ReadLine(), out var r) && r;

    Console.Write("Author name: ");
    string author = Console.ReadLine() ?? "";

    var command = $"bundle --language {string.Join(" ", langs)} --output \"{output}\"";
    if (note)
        command += " --note";
    if (!string.IsNullOrWhiteSpace(sort) && sort != "name")
        command += $" --sort {sort}";
    if (removeEmpty)
        command += " --remove-empty-lines";
    if (!string.IsNullOrWhiteSpace(author))
        command += $" --author \"{author}\"";

    var rspName = "bundle.rsp";
    await File.WriteAllTextAsync(rspName, command);
    Console.WriteLine($"✅ Response file created: {rspName}");
});

var rootCommand = new RootCommand("CLI for bundling source files")
{
    bundleCommand,
    createRspCommand
};

return await rootCommand.InvokeAsync(args);
