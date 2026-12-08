// .NET で流すときの準備：Unity と同じく、今のフォルダーをプロジェクトの根（Assets の親）にする（試験が Logs/ や Assets/ を相対の道で読むため）。
using System.IO;
using NUnit.Framework;

[SetUpFixture]
public sealed class DotnetTestSetup
{
    [OneTimeSetUp]
    public void UseProjectRoot()
    {
        var root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
        Directory.SetCurrentDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "Logs"));
    }
}
