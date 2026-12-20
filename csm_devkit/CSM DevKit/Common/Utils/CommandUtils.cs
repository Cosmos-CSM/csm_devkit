using System.IO.Abstractions;

using CSharp_Extension.Errors;

using CSM_DevKit.Common.Utils.Abstractions;

namespace CSM_DevKit.Common.Utils;


/// <inheritdoc/>
public class CommandUtils
    : ICommandUtils {

    /// <summary>
    ///     File system access.
    /// </summary>
    readonly IFileSystem _fileSys;

    /// <summary>
    ///     Creates a new instance.
    /// </summary>
    /// <param name="fileSys">
    ///     File system.
    /// </param>
    public CommandUtils(IFileSystem fileSys) {
        _fileSys = fileSys;
    }

    /// <inheritdoc/>
    public (string workingDir, bool? isSolutionDir) DeterminateWorkingDirectoryType(string? workingDir, bool strictCheck = false) {
        string runtimeDir = Environment.CurrentDirectory;
        bool? isSolutionDirectory = null;

        string workingDirectory = workingDir ?? runtimeDir;

        if (!Path.IsPathFullyQualified(workingDirectory)) {
            string deterministicRuntimeDir = runtimeDir;
            if (runtimeDir.Contains("bin")) {
                deterministicRuntimeDir = runtimeDir.Split("bin")[0];
            }

            workingDirectory = Path.GetFullPath(workingDirectory, deterministicRuntimeDir);
        }

        string[] workingDirectoryFiles = Directory.GetFiles(workingDirectory, "*", SearchOption.TopDirectoryOnly);
        foreach (string wdFile in workingDirectoryFiles) {
            if (
                wdFile.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)
                || wdFile.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase) // --> Support for .Net 9 new format
            ) {
                isSolutionDirectory = true;
                break;
            }

            if (wdFile.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)) {
                isSolutionDirectory = false;
                break;
            }
        }

        if (isSolutionDirectory == null && strictCheck)
            throw new SystemError("Working directory doesn't contain a valid solution neither project file");

        return (workingDirectory, isSolutionDirectory);
    }

    /// <inheritdoc/>
    public string[] GetDirectoryAssembliesPaths(string workingDir, int? sdkVersion = null) {
        sdkVersion ??= Environment.Version.Major;

        char sepChar = Path.DirectorySeparatorChar;
        string[] assemblyFilePaths = Directory.GetFiles(workingDir, "*.dll", SearchOption.AllDirectories);
        IEnumerable<string> binAssemblies = assemblyFilePaths.Where(
                x => {
                    if (!x.Contains($"{sepChar}bin{sepChar}"))
                        return false;
                    if (!x.Contains($"net{sdkVersion}.0"))
                        return false;
                    if (x.Contains($"{sepChar}runtimes{sepChar}"))
                        return false;

                    if (x.Contains("BuildHost"))
                        return false;

                    return true;
                }
            );

        return [.. binAssemblies];
    }

    /// <inheritdoc/>
    public string? GetSolutionDirectory(string workingDir) {
        Console.WriteLine(workingDir);
        IDirectoryInfo? current = _fileSys.DirectoryInfo.New(workingDir);
        string? solutionDirTmp = null;
        while (solutionDirTmp == null && current != null) {
            bool hasSolution = current.GetFiles().Any(f => f.Extension is ".sln" or ".slnx");

            if (hasSolution) {
                solutionDirTmp = current.FullName;
                Console.WriteLine($"IS SOlution: {solutionDirTmp}");
            }

            current = current.Parent;
        }

        return solutionDirTmp;
    }

}
