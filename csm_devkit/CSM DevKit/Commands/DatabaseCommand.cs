using CSM_DevKit.Commands.Abstractions.Bases;
using CSM_DevKit.Options;

namespace CSM_DevKit.Commands;

/// <summary>
///     Represents commands for Database interactions.
/// </summary>
public partial class DatabaseCommand : CommandBase {

    /// <summary>
    ///     Instance to track [online] option value at this command scope. 
    /// </summary>
    public static readonly OnlineOption OnlineOption = new();

    /// <summary>
    ///     Instance to track [database] option value at this command scope.
    /// </summary>
    public static readonly DatabaseOption DatabaseOption = new();

    /// <summary>
    ///     Instance to track [workingDireectory] option value at this command scope.
    /// </summary>
    public static readonly WorkingDirectoryOption WorkingDirectoryOption = new();

    /// <summary>
    ///     Creates a new instancee
    /// </summary>
    /// <param name="subCommands">
    ///     Inner sub commands.
    /// </param>
    public DatabaseCommand(params CommandBase[] subCommands)
        : base(
            "db",
            "Database update related commands",
            [
                    OnlineOption,
                    DatabaseOption,
                    WorkingDirectoryOption,
                ],
            subCommands: subCommands
        ) {
    }
}
