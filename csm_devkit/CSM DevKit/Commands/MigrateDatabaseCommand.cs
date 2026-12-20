using System.Collections.Concurrent;
using System.CommandLine;
using System.Reflection;

using CSharp_Database_Extension.Abstractions.Interfaces;
using CSharp_Database_Extension.Common.Enums;

using CSharp_Extension.Common.Extensions;
using CSharp_Extension.Common.Utils.Abstractions.Interfaces;
using CSharp_Extension.Errors;

using CSM_DevKit.Commands.Abstractions.Bases;
using CSM_DevKit.Common.Models;
using CSM_DevKit.Common.Spectre.Columns;
using CSM_DevKit.Common.Utils.Abstractions;
using CSM_DevKit.Options;

using Spectre.Console;

using CSharpMigrationFT = CSM_DevKit.Common.Constants.FileTemplates.CSharpMigrationDesigner;

namespace CSM_DevKit.Commands;

/// <summary>
///     A command that generates EntityFramework migration scripts for the database model.
/// </summary>
public class MigrateDatabaseCommand : CommandBase {

    /// <summary>
    ///     Command paramter access for Auto Select.
    /// </summary>
    public static readonly AutoSelectOption AutoSelectOption = new();

    /// <summary>
    ///     Command parameter access for Select All.
    /// </summary>
    public static readonly SelectAllOption SelectAllOption = new();

    /// <summary>
    ///     Command parameter access for Database Providers.
    /// </summary>
    public static readonly DatabaseProvidersOption DatabaseProvidersOption = new();

    /// <summary>
    ///     Command parameter access for Comment.
    /// </summary>
    public static readonly CommentOption CommentOption = new();


    /// <summary>
    ///     Command generic utils dependency.
    /// </summary>
    readonly ICommandUtils _cmdUtils;

    /// <summary>
    ///     Console utilities.
    /// </summary>
    readonly IConsoleUtils _consoleUtils;

    /// <summary>
    ///     Dependency that handles [.Net] command invokations.
    /// </summary>
    readonly IDotnetCommandUtils _dotnetCmdUtils;

    /// <summary>
    ///     Dependency that handles file templates access.
    /// </summary>
    readonly IFileTemplatesUtils _fileTemplateUtils;

    /// <summary>
    ///     Creates a new instancee.
    /// </summary>
    /// <param name="cmdUtils">
    ///     Command generic utils dependency.
    /// </param>
    public MigrateDatabaseCommand(
        ICommandUtils cmdUtils,
        IConsoleUtils consoleUtils,
        IDotnetCommandUtils dotnetCmdUtils,
        IFileTemplatesUtils fileTemplateUtils
    )
    : base(
        "migrate",
        "Generates EntityFramework migration scripts",
        [
                CommentOption,
                SelectAllOption,
                AutoSelectOption,
                DatabaseProvidersOption,
            ]
    ) {
        _cmdUtils = cmdUtils;
        _consoleUtils = consoleUtils;
        _dotnetCmdUtils = dotnetCmdUtils;
        _fileTemplateUtils = fileTemplateUtils;

        SetAction(OnAction);
    }

    /// <summary>
    ///     Action executed on command requested.
    ///     
    ///     <list type="number">
    ///         <item>
    ///             Determinates the solution to migrate working directory. 
    ///         </item>    
    ///         <item>
    ///             Determinates the available database projects to generate database-provider scoped migrations. 
    ///         </item>
    ///         <item>
    ///             Generates migrations assemblies for selected/determinated database projects
    ///         </item>
    ///     </list>
    /// </summary>  
    /// <param name="parseResult"></param>
    public void OnAction(ParseResult parseResult) {
        Progress progressView = AnsiConsole.Progress();
        progressView.AutoClear(true);
        progressView.Columns(
                new TaskDescriptionColumn(),
                new ProgressBarColumn(),
                new SpinnerColumn(),
                new CustomElapsedTimeColumn()
            );

        string solutionDir = "";
        List<DatabaseProjectMetadata> databaseProjects = [];
        progressView.Start(
                (progressContext) => {

                    // Step 1 - Determine working directory metadata.
                    string? startWorkingDir = parseResult.GetValue(DatabaseCommand.WorkingDirectoryOption);
                    (string workingDir, bool? isSolutionDir) = _cmdUtils.DeterminateWorkingDirectoryType(startWorkingDir, true);

                    // Step 2 - Get generation context.
                    (solutionDir, databaseProjects) = GetDatabaseProjects(progressContext, workingDir, isSolutionDir ?? false);
                }
            );

        // Step 3 - Determinate dbTypes to migrate and migrate them.
        (List<DatabaseProjectMetadata> Databases, List<string> migrations) = MigrateDatabases(parseResult, solutionDir, databaseProjects);
        _consoleUtils.Announce(
                $"Succesful migrations",
                new Dictionary<string, object?> {
                        { "Databases", string.Join(", ", Databases.Select(prj => prj.Name)) },
                        { "Migrations", string.Join(", ", migrations) }
                }
            );
    }

    /// <summary>
    ///     Executes the Migrations process for given <paramref name="databaseProjects"/>, generating Migrations assemblies, comfigurations and context.
    /// </summary>
    /// <param name="parseResult">
    ///     CMD Context.
    /// </param>
    /// <param name="solutionDir">
    ///     Working solution directory.
    /// </param>
    /// <param name="databaseProjects">
    ///     Database projects to migrate
    /// </param>
    /// <returns>
    ///     Migrated database projects; Generated migrations paths.
    /// </returns>
    /// <exception cref="SystemError"></exception>
    (List<DatabaseProjectMetadata> Databases, List<string> Migrations) MigrateDatabases(ParseResult parseResult, string solutionDir, List<DatabaseProjectMetadata> databaseProjects) {
        bool autoSelect = parseResult.GetValue(AutoSelectOption);
        bool selectAll = parseResult.GetValue(SelectAllOption);

        List<DatabaseProjectMetadata> toMigrateProjects = [];
        if (selectAll) {
            toMigrateProjects = databaseProjects;
        } else if (autoSelect && databaseProjects.Count == 1) {
            toMigrateProjects.Add(databaseProjects[0]);
        } else if (!autoSelect) {

            MultiSelectionPrompt<string> selectionPrompt = new() {
                Title = "Select dbTypes to migrate",
                Required = true,
                PageSize = 10,
                InstructionsText = "[grey](Press [blue]<space>[/] to toggle, "
                                    + "[green]<enter>[/] to accept)[/]",
            };

            selectionPrompt.AddChoices(
                    databaseProjects.Select(
                            dbProject => dbProject.Name
                        )
                );

            List<string> selectedDatabases = AnsiConsole.Prompt(selectionPrompt);

            foreach (string selectedDatabase in selectedDatabases) {
                DatabaseProjectMetadata dbProjectCtx = databaseProjects.FirstOrDefault(
                        dbProject => dbProject.Name == selectedDatabase
                    );

                toMigrateProjects.Add(dbProjectCtx);
            }
        }


        // Performing migration.
        DatabaseProviders[] toUseProviders = [];
        DatabaseProviders[]? cmdProviders = parseResult.GetValue(DatabaseProvidersOption);
        if (cmdProviders != null && cmdProviders.Length > 0) {
            toUseProviders = [.. cmdProviders];
        } else {

            MultiSelectionPrompt<DatabaseProviders> providerSelectionPrompt = new() {
                Title = "Select database providers for migrations",
                Required = true,
                PageSize = 10,
                InstructionsText = "[grey](Press [blue]<space>[/] to toggle, "
                                    + "[green]<enter>[/] to accept)[/]",
            };

            providerSelectionPrompt.AddChoices(
                    DatabaseProviders.PostgresSQL,
                    DatabaseProviders.SQLServer
                );


            toUseProviders = [.. AnsiConsole.Prompt(providerSelectionPrompt)];
        }

        ConcurrentBag<string> migrations = [];
        List<Task<DatabaseProjectMetadata>> migrationTasks = [];
        foreach (DatabaseProjectMetadata toMigrateProject in toMigrateProjects) {
            string comment = parseResult.GetValue(CommentOption) ?? Guid.NewGuid().ToString();
            Task<DatabaseProjectMetadata> asyncMigration = Task.Run(
                    async () => {
                        Status statusView = AnsiConsole.Status().Spinner(Spinner.Known.Aesthetic);
                        statusView.SpinnerStyle(
                                Style.Parse("teal")
                            );

                        await statusView.StartAsync(
                                $"  Migrating database project [teal]{toMigrateProject.Name}[/]",
                                async (statusContext) => {

                                    foreach (DatabaseProviders provider in toUseProviders) {
                                        statusContext.Status($"Detecting ({provider}) migration project");
                                        string migrationName = $"{toMigrateProject.Assembly.GetName().Name}.{provider}";

                                        DirectoryInfo slnDirInfo = new(solutionDir);
                                        FileInfo? prjFile = slnDirInfo.GetFiles($"{migrationName}.csproj", SearchOption.AllDirectories).FirstOrDefault();

                                        // Provider migrations project doesn´t exist, we create one.
                                        if (prjFile == null) {
                                            statusContext.Status($"Creating migration project for {provider}");
                                            _dotnetCmdUtils.CreateProject(migrationName, solutionDir);
                                            prjFile = slnDirInfo.GetFiles($"{migrationName}.csproj", SearchOption.AllDirectories).FirstOrDefault();
                                        }

                                        if (prjFile == null)
                                            throw new SystemError(
                                                    "Migrations project not found",
                                                    data: new Dictionary<string, object?> {
                                                        { "Project Name", migrationName },
                                                        { "Solution Dir", solutionDir },
                                                    }
                                                );

                                        // Here we have the provider migrations project.
                                        statusContext.Status($"Referencing database context project");
                                        string slnDbPrjRelative = Path.GetRelativePath(solutionDir, $"{toMigrateProject.Location}{Path.DirectorySeparatorChar}{migrationName}.csproj");

                                        // Referencing database context.
                                        SystemCommandOutput databaseReferenceOutput = _dotnetCmdUtils.Reference(migrationName, toMigrateProject.Assembly.GetName().Name ?? "", solutionDir);
                                        if (databaseReferenceOutput.ExitCode != 0) {
                                            throw new SystemError(databaseReferenceOutput.Error);
                                        }

                                        statusContext.Status($"Referencing EF Design package");
                                        _dotnetCmdUtils.Reference(
                                                migrationName,
                                                "Microsoft.EntityFrameworkCore.Design",
                                                solutionDir,
                                                referenceType: "package"
                                            ); // Referencing EF Design System.

                                        string providerPackage = provider switch {
                                            DatabaseProviders.PostgresSQL => "Npgsql.EntityFrameworkCore.PostgreSQL",
                                            DatabaseProviders.SQLServer => "Microsoft.EntityFrameworkCore.SqlServer",

                                            _ => throw new SystemError($"Unsupported database provider ({provider})")
                                        };

                                        statusContext.Status($"Referencing EF Provider Scoped package");
                                        _dotnetCmdUtils.Reference(
                                                migrationName,
                                                providerPackage,
                                                solutionDir,
                                                referenceType: "package"
                                            ); // Referencing EF Provider package.

                                        statusContext.Status($"Referencing CSharp Extension Database package");
                                        _dotnetCmdUtils.Reference(
                                                migrationName,
                                                "CSharp.Database.Extension",
                                                solutionDir,
                                                referenceType: "package"
                                            );

                                        // --> Configuring project. 
                                        string templateClassFile = Path.Combine(prjFile!.Directory!.FullName, "Class1.cs");
                                        if (File.Exists(templateClassFile)) {
                                            File.Delete(templateClassFile);
                                        }

                                        statusContext.Status($"Generating migrations design factory file");
                                        string designerFileName = $"{migrationName}.Designer";
                                        string designerFilePath = Path.Combine(prjFile!.Directory!.FullName, $"{designerFileName}.cs");
                                        string providerMethod = provider switch {
                                            DatabaseProviders.SQLServer => "UseSqlServer",
                                            DatabaseProviders.PostgresSQL => "UseNpgsql",
                                            _ => throw new SystemError(
                                                    $"Unsupported database provider",
                                                    data: new Dictionary<string, object?> {
                                                        { "Provider", provider }
                                                    }
                                                ),
                                        };

                                        Dictionary<string, string> replacements = new Dictionary<string, string>() {
                                            { CSharpMigrationFT.NamespaceToken, migrationName },
                                            { CSharpMigrationFT.DateToken, DateTime.UtcNow.ToString() },
                                            { CSharpMigrationFT.DatabaseContextToken, toMigrateProject.DatabaseContext.Name },
                                            { CSharpMigrationFT.DatabaseProviderToken, $"{nameof(DatabaseProviders)}.{provider}" },
                                            { CSharpMigrationFT.ClassNameToken, designerFileName.Replace('.', '_') }
                                        };

                                        string fileTemplate = _fileTemplateUtils.Get(CSharpMigrationFT.FileName);
                                        fileTemplate = fileTemplate.ReplaceTokens(replacements);


                                        await File.WriteAllTextAsync(designerFilePath, fileTemplate);

                                        statusContext.Status("Restoring solution after generation");
                                        _dotnetCmdUtils.Restore(solutionDir);

                                        statusContext.Status($"Generating EF Migration");
                                        SystemCommandOutput commandOutput = _dotnetCmdUtils.EntityFrameworkMigrate(
                                                solutionDir,
                                                comment,
                                                Path.GetRelativePath(
                                                        solutionDir,
                                                        prjFile.FullName
                                                    )
                                            );

                                        if (commandOutput.ExitCode != 0) {
                                            throw new SystemError(
                                                    $"Entity Framework Migrate error",
                                                    data: new Dictionary<string, object?> {
                                                        { "Output", commandOutput.Output },
                                                        { "ExitCode", commandOutput.ExitCode }
                                                    }
                                                );
                                        }

                                        migrations.Add(migrationName);
                                    }
                                }
                            );

                        return toMigrateProject;
                    }
                );

            migrationTasks.Add(asyncMigration);
        }

        Task.WaitAll(migrationTasks);

        IEnumerable<DatabaseProjectMetadata> generatedMigrations = migrationTasks.Select(task => task.Result);

        return ([.. generatedMigrations], [.. migrations]);
    }

    /// <summary>
    ///     Step 2. Get database projects from working directory.
    /// </summary>
    /// <param name="progressContext">
    /// </param>
    /// <param name="workingDir"></param>
    /// <param name="isSolutionDir"></param>
    /// <returns></returns>
    /// <exception cref="SystemError"></exception>
    (string solutionDir, List<DatabaseProjectMetadata> dbProjMetadatas) GetDatabaseProjects(ProgressContext progressContext, string workingDir, bool isSolutionDir) {
        ProgressTask task = progressContext.AddTask(
                    "Determinating solution directory",
                    maxValue: 4
                );

        string solutionDir = _cmdUtils.GetSolutionDirectory(workingDir)
            ?? throw new SystemError($"Unable to determinate solution directory for current project working directory ({workingDir})");

        task.Increment(1);
        task.Description = "Building solution assemblies";

        _dotnetCmdUtils.Build(solutionDir);

        // Getting dll assemblies that are from dbTypes.
        task.Increment(1);
        task.Description = "Tracking assemblies";

        string[] binAsms = _cmdUtils.GetDirectoryAssembliesPaths(solutionDir);

        task.Increment(1);
        task.Description = "Detecting database assemblies";

        List<DatabaseProjectMetadata> dbProjsMetadatas = [];
        foreach (string binAsm in binAsms) {
            Assembly asm = Assembly.LoadFrom(binAsm);
            AssemblyName asmName = asm.GetName();
            Type[] assemblyTypes = asm.GetTypes();

            IEnumerable<Type> dbTypes = assemblyTypes
                .Where(
                        (type) => type.IsClass && !type.IsAbstract && typeof(IDatabase).IsAssignableFrom(type) && type.Assembly.GetName().Name == asmName.Name
                    );
            if (!dbTypes.Any())
                continue;

            if (dbTypes.Count() > 1) {
                throw new SystemError(
                        $"Only one database context is expected per asm",
                        data: new Dictionary<string, object?> {
                            { "Assembly", asm.FullName },
                            { "Database Contexts", string.Join(", ", dbTypes.Select(db => db.FullName)) }
                        }
                    );
            }

            if (dbProjsMetadatas.Any(dbPrjMetadata => dbPrjMetadata.DatabaseContext.Name == dbTypes.First()?.Name))
                continue;

            DirectoryInfo? acumProjDir = new(
                    Path.GetDirectoryName(asm.Location)!
                );
            string? projectDir = null;
            while (acumProjDir != null && projectDir == null) {
                if (acumProjDir.EnumerateFiles("*.csproj").Any()) {
                    projectDir = acumProjDir.FullName;
                }

                acumProjDir = acumProjDir.Parent;
            }

            if (projectDir == null) {
                throw new SystemError($"Unable to determinate project dir for asm ({asm.Location})");
            }

            dbProjsMetadatas.Add(
                    new DatabaseProjectMetadata {
                        Assembly = asm,
                        Location = projectDir,
                        DatabaseContext = dbTypes.First(),
                        Name = $"{asmName.Name}({asmName.Version})" ?? string.Empty,
                    }
                );
        }

        if (dbProjsMetadatas.Count == 0) {
            task.StopTask();
            throw new SystemError("Context projects doesn´t contain any database to migrate");
        }

        task.Increment(1);
        return (solutionDir, dbProjsMetadatas);
    }
}
