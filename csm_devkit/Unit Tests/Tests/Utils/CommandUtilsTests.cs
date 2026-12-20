using System.IO.Abstractions.TestingHelpers;

using CSM_DevKit.Common.Utils;

namespace Unit_Tests.Tests.Utils;

/// <summary>
///     Tests class for <see cref="CommandUtils"/>
/// </summary>
public class CommandUtilsTests {

    static readonly MockFileSystem fileSysMock = new();

    /// <summary>
    ///     Command instance.
    /// </summary>
    readonly CommandUtils command = new(fileSysMock);



    /// <summary>
    ///     
    /// </summary>
    [Fact]
    public void GetSolutionDirectory_TracksCorrectlyDirectory_FromProjectDirectory() {
        //Arrange
        string root = fileSysMock.Path.GetPathRoot(
                Environment.CurrentDirectory
            )!;
        string exSlnDir = fileSysMock.Path.Combine(
            root,
            "Solutions",
            "TestSolution"
        );
        string prjDir = fileSysMock.Path.Combine(
            exSlnDir,
            "TestProject"
        );
        fileSysMock.AddDirectory(prjDir);
        fileSysMock.AddFile(
                fileSysMock.Path.Combine(exSlnDir, "TestSolution.sln"),
                new MockFileData("Solution")
            );

        //Act
        string? slnDir = command.GetSolutionDirectory(prjDir);

        //Assert
        Assert.False(
                string.IsNullOrWhiteSpace(slnDir),
                $"Solution directory found shouldn't be null nor empty"
            );
        Assert.Equal(exSlnDir, slnDir);
    }
}
