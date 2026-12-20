using System.CommandLine;
using System.Data;
using System.Reflection;

using CSharp_Database_Extension.Abstractions.Bases;
using CSharp_Database_Extension.Abstractions.Interfaces;
using CSharp_Database_Extension.Common.Models.Abstractions.Interfaces;

using CSharp_Extension.Errors;

using CSM_DevKit.Commands.Abstractions.Bases;
using CSM_DevKit.Common.Spectre.Columns;
using CSM_DevKit.Common.Utils.Abstractions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

using Spectre.Console;

namespace CSM_DevKit.Commands;

/// <summary>
///     Represents the database synchronize command, used to apply EF Shaped databases migrations to local instances.
/// </summary>
public class SyncDatabaseCommand : CommandBase {

    /// <summary>
    ///     Command utils dependency.
    /// </summary>
    readonly ICommandUtils _cmdUtils;

    /// <summary>
    ///     Dotnet Commands utils dependency.
    /// </summary>
    readonly IDotnetCommandUtils _dotnetCmdUtils;

    /// <summary>
    ///     Creates a new instance.
    /// </summary>
    public SyncDatabaseCommand(
            ICommandUtils cmdUtils,
            IDotnetCommandUtils dotnetCmdUtils
        ) : base(
        "sync",
        "Synchronizes local database instances with database migrations"
        ) {
        _cmdUtils = cmdUtils;
        _dotnetCmdUtils = dotnetCmdUtils;

        SetAction(OnAction);
    }

    /// <summary>
    ///     Action triggered on command invokation.
    /// </summary>
    /// <param name="parseResult">
    ///     CMD context.
    /// </param>
    public async Task OnAction(ParseResult parseResult) {
        // Based on working directory we determine if we are at a solution or project based working dir.
        string? initWorkingDir = parseResult.GetValue(DatabaseCommand.WorkingDirectoryOption);
        (string workingDir, bool? isSlnDir) = _cmdUtils.DeterminateWorkingDirectoryType(initWorkingDir, true);

        Dictionary<string, object> viableDbs = DeterminateViableDatabases(workingDir, !(isSlnDir ?? false));
        List<string> toSyncDbs = [];
        if (viableDbs.Count <= 0) {
            throw new SystemError(
                "Undeterminated viable databases for synchronization.",
                    data: new Dictionary<string, object?> {
                        { "Working Dir", workingDir }
                    }
                );
        } else if (viableDbs.Count == 1) {
            toSyncDbs = [
                    viableDbs.First().Key
                ];
        } else {
            toSyncDbs = AnsiConsole.Prompt(
                new MultiSelectionPrompt<string>().AddChoices(
                        viableDbs.Select(
                                viableDb => viableDb.Key
                            )
                    )
                );
        }

        Progress progressView = AnsiConsole.Progress().Columns(
                new TaskDescriptionColumn(),
                new ProgressBarColumn {
                },
                new PercentageColumn(),
                new CustomElapsedTimeColumn()
            )
            .AutoClear(false);

        Type dbFacadeType = typeof(RelationalDatabaseFacadeExtensions);
        PropertyInfo? dbCtxDbProp = typeof(DbContext).GetProperty(nameof(DbContext.Database));
        MethodInfo? dbFacadeMigrateMethod = dbFacadeType.GetMethod(
                nameof(RelationalDatabaseFacadeExtensions.MigrateAsync),
                [
                    typeof(DatabaseFacade),
                    typeof(CancellationToken)
                ]
            );
        MethodInfo? getPendingMigrationsAsync = dbFacadeType.GetMethod(nameof(RelationalDatabaseFacadeExtensions.GetPendingMigrationsAsync));
        MethodInfo? migrateAsync = dbFacadeType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(
                method => {
                    if (method.Name != nameof(RelationalDatabaseFacadeExtensions.MigrateAsync))
                        return false;

                    ParameterInfo[] parameters = method.GetParameters();
                    return parameters.Length == 2 && parameters[1].ParameterType == typeof(CancellationToken);
                }
            );

        if (dbCtxDbProp == null || getPendingMigrationsAsync == null || migrateAsync == null || dbFacadeMigrateMethod == null) {
            return;
        }

        await progressView.StartAsync(
                async progressCtx => {
                    List<Task> syncTasks = [];
                    foreach (string toSyncDb in toSyncDbs) {
                        object dbRef = viableDbs[toSyncDb];
                        Task syncTask = Task.Run(
                                async () => {
                                    object? dbFacade = dbCtxDbProp.GetValue(dbRef);
                                    if (dbFacade == null) {
                                        return;
                                    }

                                    IEnumerable<string> pendingMigrations = await (Task<IEnumerable<string>>)getPendingMigrationsAsync.Invoke(null, [dbFacade, CancellationToken.None])!;
                                    ProgressTask taskCtx = progressCtx.AddTask($"Synchronizing: {toSyncDb} with [yellow] {pendingMigrations.Count()} pending migrations [/]");

                                    Task migrationTask = (Task)migrateAsync.Invoke(
                                            null,
                                            [dbFacade, CancellationToken.None]
                                        )!;

                                    await migrationTask;
                                    taskCtx.Value = 100;
                                }
                            );

                        syncTasks.Add(syncTask);
                    }

                    await Task.WhenAll(syncTasks);
                }
            );
    }

    /// <summary>
    ///     Determinates the viable database conteext to be synchronized.
    /// </summary>
    /// <param name="workingDir">
    ///     Working directory to determinate viable databases.
    /// </param>
    /// <param name="isPrjDir">
    ///     Whether current working directory is project or solution scoped.
    /// </param>
    /// <returns>
    ///     Determinated viable databases for synchronization.
    ///     <list type="bullet">
    ///         <item>
    ///             <c>Key</c>: The database descriptive name, as: {DbContextName} ({DbContextSignature}) {{{DbContextProvider}}} 
    ///         </item>
    ///         <item>
    ///             <c>Value</c>: The database context built instance.
    ///         </item>
    ///     </list> 
    /// </returns>
    Dictionary<string, object> DeterminateViableDatabases(string workingDir, bool isPrjDir) {
        Status statusView = AnsiConsole.Status();

        Dictionary<string, object> viableDatabases = [];
        statusView.Start(
                "Loading data for database synchronization",
                statusCtx => {
                    statusCtx.Status("Building working directory assemblies");
                    _dotnetCmdUtils.Build(
                            workingDir,
                            !isPrjDir ? null : ["EnableDynamicLoading=true"] //This attribute allows the plugin to be built with their dependencies.
                        );

                    // After getting sanitized working directory, we get all .csproj metadata to determine database dependencies.
                    statusCtx.Status("Determinating viable databases");
                    string[] prjMetadatas = Directory.GetFiles(workingDir, "*.csproj", SearchOption.AllDirectories);

                    foreach (string prjMetadata in prjMetadatas) {
                        string? prjDir = Path.GetDirectoryName(prjMetadata);
                        if (prjDir == null)
                            continue;

                        string prjFileName = Path.GetFileNameWithoutExtension(prjMetadata);
                        string? prjPluginPath = Directory
                            .EnumerateFiles(
                                prjDir,
                                $"{prjFileName}.dll",
                                SearchOption.AllDirectories
                            )
                            .Where(path =>
                                path.Contains(
                                    $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
                                    StringComparison.OrdinalIgnoreCase
                                )
                            )
                            .OrderByDescending(File.GetLastWriteTimeUtc)
                            .FirstOrDefault();
                        if (prjPluginPath == null)
                            continue;

                        Assembly prjAsm = Assembly.LoadFrom(prjPluginPath);
                        Type[] prjAsmTypes = prjAsm.GetTypes();

                        IEnumerable<Type> designerReflecs = prjAsmTypes.Where(
                                type => {
                                    Type? resolvedType = type;
                                    while (resolvedType != null) {
                                        Type dbDesignerType = typeof(DatabaseDesignerBase<>);
                                        if (
                                            resolvedType.IsGenericType
                                        ) {
                                            Type genericDef = resolvedType.GetGenericTypeDefinition();

                                            if (genericDef.Name == dbDesignerType.Name)
                                                return true;
                                        }

                                        resolvedType = resolvedType.BaseType!;
                                    }

                                    return false;
                                }
                            );

                        AssemblyName prjAsmName = prjAsm.GetName();
                        if (!designerReflecs.Any() || prjAsmName.Name == null)
                            continue;

                        foreach (Type designerReflec in designerReflecs) {
                            object? designerInst = Activator.CreateInstance(designerReflec);
                            if (designerInst == null)
                                continue;

                            MethodInfo? createDbMethod = designerReflec.GetMethod(nameof(DatabaseDesignerBase<>.CreateDbContext));
                            if (createDbMethod == null)
                                continue;

                            object? dbInst = createDbMethod.Invoke(
                                    designerInst,
                                    [
                                            Array.Empty<string>()
                                        ]
                                );
                            if (dbInst == null)
                                continue;

                            Type dbInstType = dbInst.GetType();
                            bool isDatabase = dbInstType
                                .GetInterfaces()
                                .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDatabase<>));

                            if (!isDatabase)
                                continue;

                            IDatabaseMetadata? dbOptions = (IDatabaseMetadata?)dbInstType.GetProperty(nameof(IDatabase<>.DatabaseOptions))?.GetValue(dbInst);

                            viableDatabases.Add($"{dbInst.GetType().Name} ({dbOptions?.Signature}) {{{dbOptions?.Provider}}}", dbInst);
                        }
                    }
                }
            );

        return viableDatabases;
    }
}
