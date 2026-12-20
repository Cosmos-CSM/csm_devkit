using System.CommandLine;

namespace CSM_DevKit.Commands.Abstractions.Bases;

/// <summary>
///     Represents a base cli command.
/// </summary>
public class CommandBase
    : Command {

    /// <summary>
    ///     Command options references.
    /// </summary>
    public Option[] ParentOptions { get; init; }

    /// <summary>
    ///     Creates a new instance.
    /// </summary>
    /// <param name="name">
    ///     Command name.
    /// </param>
    /// <param name="description">
    ///     Command description.
    /// </param>
    /// <param name="options">
    ///     Command options.
    /// </param>
    /// <param name="parentOptions">
    ///     Command shared from parent options.
    /// </param>
    /// <param name="subCommands">
    ///     Command inner sub-commands.
    /// </param>
    public CommandBase(string name, string? description, Option[]? options = null, Option[]? parentOptions = null, CommandBase[]? subCommands = null)
        : base(name, description) {
        options ??= [];
        ParentOptions = parentOptions ?? [];

        foreach (Option option in options) {
            Add(option);
        }

        subCommands ??= [];
        foreach (CommandBase subCommand in subCommands) {
            Add(subCommand);
        }
    }
}
