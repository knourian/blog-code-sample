using Core;

if (args.Length != 1)
{
    await Console.Error.WriteLineAsync("Usage: Cli <markdown-file>").ConfigureAwait(false);
    return 2;
}
try
{
    var markdown = await File.ReadAllTextAsync(args[0]).ConfigureAwait(false);
    Console.Write(Toc.Generate(markdown));
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
{
    await Console.Error.WriteLineAsync(ex.Message).ConfigureAwait(false);
    return 1;
}
