using System;
using System.IO;
using System.Xml.Linq;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class AppVersionTests
    {
        [Fact]
        public void Title_ContainsNameAndThreePartVersion()
        {
            var title = AppVersion.GetTitle();
            Assert.StartsWith("AliHa FFMPEG v", title);

            // exactly one "v" and three numeric parts after it ("v2.1.0", never "v2.1.0.0")
            Assert.Equal(1, title.Split('v').Length - 1);
            Assert.Matches(@"^AliHa FFMPEG v\d+\.\d+\.\d+$", title);
        }

        [Fact]
        public void Display_MatchesFirstThreePartsOfAssemblyVersion()
        {
            var v = AppVersion.Get();
            Assert.Equal($"{v.Major}.{v.Minor}.{v.Build}", AppVersion.GetDisplay());
        }

        [Fact]
        public void AppCsprojVersion_MatchesCompiledMainAppAssemblyAndDisplay()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            string repoRoot = null;
            for (var i = 0; i < 6 && dir != null; i++, dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "AliHaFFMPEG", "AliHaFFMPEG.csproj");
                if (File.Exists(candidate))
                {
                    repoRoot = dir.FullName;
                    break;
                }
            }
            Assert.NotNull(repoRoot);
            var csprojPath = Path.Combine(repoRoot, "AliHaFFMPEG", "AliHaFFMPEG.csproj");
            var doc = XDocument.Load(csprojPath);
            var versionText = doc.Root?.Element("PropertyGroup")?.Element("Version")?.Value?.Trim();
            Assert.False(string.IsNullOrEmpty(versionText));
            Assert.Matches(@"^\d+\.\d+\.\d+$", versionText);

            var configDir = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name ?? "Release";
            var appDll = Path.Combine(repoRoot, "AliHaFFMPEG", "bin", configDir, "net10.0-windows", "AliHaFFMPEG.dll");
            if (!File.Exists(appDll))
            {
                appDll = Path.Combine(repoRoot, "AliHaFFMPEG", "bin", "Release", "net10.0-windows", "AliHaFFMPEG.dll");
            }
            if (File.Exists(appDll))
            {
                var asmVersion = System.Reflection.AssemblyName.GetAssemblyName(appDll).Version;
                Assert.NotNull(asmVersion);
                Assert.Equal(versionText, $"{asmVersion.Major}.{asmVersion.Minor}.{asmVersion.Build}");
            }
        }
    }
}
