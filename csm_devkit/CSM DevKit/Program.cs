
using System.CommandLine;
using System.IO.Abstractions;

using CSharp_Extension.Common.Utils;
using CSharp_Extension.Common.Utils.Abstractions.Interfaces;
using CSharp_Extension.Errors.Abstractions.Interfaces;

using CSM_DevKit.Commands;
using CSM_DevKit.Common.Utils;
using CSM_DevKit.Common.Utils.Abstractions;

internal class Program {
    private static int Main(string[] args) {


        ICommandUtils cmdUtils = new CommandUtils(
                new FileSystem()
            );
        IConsoleUtils consoleUtils = new ConsoleUtils();
        IDotnetCommandUtils dotnetCmdUtils = new DotnetCommandUtils();
        IFileTemplatesUtils fileTemplateUtils = new FileTemplatesUtils();

        try {
            MigrateDatabaseCommand migrateDatabaseCommand = new(cmdUtils, consoleUtils, dotnetCmdUtils, fileTemplateUtils);
            SyncDatabaseCommand syncDatabaseCommand = new(cmdUtils, dotnetCmdUtils);

            DatabaseCommand databaseCommand = new(migrateDatabaseCommand, syncDatabaseCommand);

            RootCommand rootCommand = new("Provides utilities methods for CSM developers and maintainers") {
                Subcommands = {
                    databaseCommand,
                },
                Aliases = {
                    "csm",
                    "cdk",
                    "dk"
                },
            };

            return rootCommand
                .Parse(args)
                .Invoke(
                    new InvocationConfiguration {
                        EnableDefaultExceptionHandler = false,
                    }
                );
        } catch (Exception x) when (x is IError error) {
            consoleUtils.Error(error);
            return -1;
        } catch (Exception x) when (x.InnerException is IError error) {
            consoleUtils.Error(error);
            return -1;
        } catch (Exception x) {
            consoleUtils.Error(x.Message);
            return -1;
        }
    }
}