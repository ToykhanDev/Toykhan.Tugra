namespace Toykhan.Tugra.Tests;

// Golden files keep what the library wrote, byte for byte, so that any change of an output is seen, on every system. They are written anew
// with TUGRA_UPDATE_GOLDEN=1 and then reviewed; never on CI, where a test that writes its own expectation would pass whatever it got.
internal static class Golden
{
    internal const string UpdateVariable = "TUGRA_UPDATE_GOLDEN";

    // The folder golden of the test project, which is found above the folder that the tests run in: the files are compared where they are
    // kept, and written there.
    internal static string Folder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Toykhan.Tugra.Tests.csproj")))
            {
                return Path.Combine(folder.FullName, "golden");
            }
        }

        throw new InvalidOperationException("The folder of the test project is not above the folder of the tests.");
    }

    // Whether the files are to be written, given the values of the update variable and of CI; null for a variable that is not set.
    internal static bool Updating(string? update, string? ci)
    {
        if (update != "1")
        {
            return false;
        }

        return ci is null
            ? true
            : throw new InvalidOperationException($"{UpdateVariable} cannot be used on CI, where the golden files are only compared.");
    }

    // Null when the file has these bytes, or else what is wrong and what to do; when updating, the file is written.
    internal static string? Difference(string folder, string name, byte[] actual, bool update)
    {
        var path = Path.Combine(folder, name);
        if (update)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, actual);
            return null;
        }

        if (!File.Exists(path))
        {
            return $"The golden file {name} is missing: run the tests with {UpdateVariable}=1 to write it, and review it.";
        }

        return File.ReadAllBytes(path).AsSpan().SequenceEqual(actual)
            ? null
            : $"The output differs from the golden file {name}: if the change is meant, write it with {UpdateVariable}=1 and review it.";
    }
}
