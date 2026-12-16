using System;
using System.IO;
using System.Text;
using SharpGTA.Assets;
using SharpGTA.Data;
using SharpGTA.Headless;
using SharpGTA.IO;

namespace SharpGTA.Tests
{
    /// <summary>
    /// Cutscene packs (`ANIM/cuts.img`) are the biggest IFP corpus in both games, so the reader
    /// has to work through the streaming directory and not only on loose files.
    /// </summary>
    public sealed class IfpScanTests
    {
        [Test]
        public void LoadsAndScansIfpEntriesFromImages()
        {
            using (TemporaryDirectory temporary = new TemporaryDirectory())
            {
                CreateImage(temporary, "MODELS/GTA3.IMG", "GOOD.IFP");
                using (GameDataLoader loader = new GameDataLoader(
                    new WorldTestDefinition(GameId.III, DataSchema.III, 20),
                    new PhysicalGameFileSystem(temporary.Path)))
                {
                    loader.LoadInitialImage();

                    IfpDocument document = loader.LoadIfpEntry("GOOD.IFP");
                    Assert.Equal(1, document.Blocks.Length);
                    Assert.Equal("cut", document.Blocks[0].Name);
                    Assert.Equal(1, document.AnimationCount);
                    IfpAnimation animation = document.Blocks[0].Animations[0];
                    Assert.Equal("cs_intro", animation.Name);
                    Assert.Equal(2, animation.Sequences.Length);
                    Assert.Near(0.5f, animation.Duration);

                    IfpScanReport report = loader.ScanIfp();
                    Assert.Equal(1, report.FileCount);
                    Assert.Equal(0, report.FailedFileCount);
                    Assert.Equal(0, report.EmptyFileCount);
                    Assert.Equal(1, report.BlockCount);
                    Assert.Equal(1, report.AnimationCount);
                    Assert.Equal(2, report.SequenceCount);
                    Assert.Equal(3, report.FrameCount);
                    Assert.Near(0.5f, report.LongestDuration);
                    Assert.Equal(0, report.Failures.Count);
                }
            }
        }

        [Test]
        public void ScannerSeparatesEmptyAndMalformedEntriesAndContinues()
        {
            using (TemporaryDirectory temporary = new TemporaryDirectory())
            {
                CreateMixedImage(temporary);
                using (GameDataLoader loader = new GameDataLoader(
                    new WorldTestDefinition(GameId.III, DataSchema.III, 20),
                    new PhysicalGameFileSystem(temporary.Path)))
                {
                    loader.LoadInitialImage();
                    IfpScanReport report = loader.ScanIfp();
                    // A zero-sized DIR placeholder is empty, not failed, exactly like the DFF scan.
                    Assert.Equal(3, report.FileCount);
                    Assert.Equal(1, report.EmptyFileCount);
                    Assert.Equal(1, report.FailedFileCount);
                    Assert.Equal(1, report.Failures.Count);
                    Assert.Equal("BAD.IFP", report.Failures[0].Name);
                    Assert.True(report.Failures[0].Message.Length != 0);
                    // The broken pack must not hide the good one behind it in directory order.
                    Assert.Equal(1, report.AnimationCount);
                    Assert.Equal(2, report.SequenceCount);
                    Assert.Equal(3, report.FrameCount);
                }
            }
        }

        [Test]
        public void MissingEntryIsAnErrorThatNamesIt()
        {
            using (TemporaryDirectory temporary = new TemporaryDirectory())
            {
                CreateImage(temporary, "MODELS/GTA3.IMG", "GOOD.IFP");
                using (GameDataLoader loader = new GameDataLoader(
                    new WorldTestDefinition(GameId.III, DataSchema.III, 20),
                    new PhysicalGameFileSystem(temporary.Path)))
                {
                    loader.LoadInitialImage();
                    AssetFormatException exception = Assert.Throws<AssetFormatException>(delegate
                    {
                        loader.LoadIfpEntry("NOPE.IFP");
                    });
                    Assert.True(exception.Message.IndexOf("NOPE.IFP", StringComparison.Ordinal) >= 0,
                        "The error must name the missing entry: " + exception.Message);
                }
            }
        }

        [Test]
        public void ScanCoversEveryRegisteredImage()
        {
            using (TemporaryDirectory temporary = new TemporaryDirectory())
            {
                CreateImage(temporary, "MODELS/GTA3.IMG", "PLAYER.IFP");
                CreateImage(temporary, "ANIM/cuts.img", "CUT.IFP");
                using (GameDataLoader loader = new GameDataLoader(
                    new WorldTestDefinition(GameId.III, DataSchema.III, 20),
                    new PhysicalGameFileSystem(temporary.Path)))
                {
                    Assert.True(loader.LoadImage("MODELS/GTA3.IMG"));
                    Assert.True(loader.LoadImage("ANIM/cuts.img"));
                    // A cutscene pack is loaded next to the model image, not instead of it.
                    Assert.NotNull(loader.LoadIfpEntry("PLAYER.IFP"));
                    Assert.NotNull(loader.LoadIfpEntry("CUT.IFP"));
                    IfpScanReport report = loader.ScanIfp();
                    Assert.Equal(2, report.FileCount);
                    Assert.Equal(2, report.AnimationCount);
                    Assert.Equal(4, report.SequenceCount);
                    Assert.Equal(6, report.FrameCount);
                }
            }
        }

        [Test]
        public void HeadlessReadsIfpEntriesAndScansThem()
        {
            using (TemporaryDirectory temporary = new TemporaryDirectory())
            {
                CreateMixedImage(temporary);
                string output;
                string error;
                int exit = Invoke(new string[]
                {
                    "--game", "iii", "--root", temporary.Path, "--img", "MODELS/GTA3.IMG",
                    "--ifp-entry", "GOOD.IFP", "--ifp-animation", "cs_intro", "--ticks", "0"
                }, out output, out error);
                Assert.Equal(0, exit, error);
                // The existing IFP: shape is reused for entries, only the source says IMG:.
                Assert.True(output.IndexOf(
                    "IFP: source=IMG:GOOD.IFP blocks=1 animations=1 sequences=2 frames=3 " +
                    "translated=1 scaled=0 longest=0.5", StringComparison.Ordinal) >= 0, output);
                Assert.True(output.IndexOf(
                    "IFP-Animation: block=cut name=cs_intro sequences=2 frames=2 duration=0.5",
                    StringComparison.Ordinal) >= 0, output);

                exit = Invoke(new string[]
                {
                    "--game", "iii", "--root", temporary.Path, "--img", "MODELS/GTA3.IMG",
                    "--ifp-scan", "--ticks", "0"
                }, out output, out error);
                Assert.Equal(0, exit, error);
                Assert.True(output.IndexOf(
                    "IFP-Scan: files=3 failed=1 empty=1 animations=1 sequences=2 frames=3 longest=0.5",
                    StringComparison.Ordinal) >= 0, output);
                Assert.True(output.IndexOf("IFP-Scan-Error: BAD.IFP - ", StringComparison.Ordinal) >= 0,
                    output);
            }
        }

        [Test]
        public void HeadlessRejectsIfpEntriesWithoutAnImage()
        {
            using (TemporaryDirectory temporary = new TemporaryDirectory())
            {
                CreateMixedImage(temporary);
                string output;
                string error;
                int exit = Invoke(new string[]
                {
                    "--game", "iii", "--root", temporary.Path, "--ifp-entry", "GOOD.IFP", "--ticks", "0"
                }, out output, out error);
                Assert.Equal(2, exit);
                Assert.True(error.IndexOf("--ifp-entry requires --img", StringComparison.Ordinal) >= 0,
                    error);

                // A name that is simply absent is a load error, not a silent empty document.
                exit = Invoke(new string[]
                {
                    "--game", "iii", "--root", temporary.Path, "--img", "MODELS/GTA3.IMG",
                    "--ifp-entry", "NOPE.IFP", "--ticks", "0"
                }, out output, out error);
                Assert.Equal(1, exit);
                Assert.True(error.IndexOf("NOPE.IFP", StringComparison.Ordinal) >= 0, error);
            }
        }

        /// <summary>One good IFP entry in an otherwise empty image.</summary>
        private static void CreateImage(TemporaryDirectory temporary, string imagePath, string name)
        {
            byte[] ifp = GoodIfp();
            byte[] directory;
            using (MemoryStream stream = new MemoryStream())
            {
                BinaryWriter writer = new BinaryWriter(stream);
                WriteEntry(writer, 0, 2, name);
                writer.Flush();
                directory = stream.ToArray();
            }
            byte[] image = new byte[ImgDirectory.SectorSize * 2];
            Buffer.BlockCopy(ifp, 0, image, 0, ifp.Length);
            temporary.WriteBytes(ChangeExtension(imagePath, ".DIR"), directory);
            temporary.WriteBytes(imagePath, image);
        }

        /// <summary>GOOD.IFP, a malformed pack and a zero-sized placeholder, in directory order.</summary>
        private static void CreateMixedImage(TemporaryDirectory temporary)
        {
            byte[] ifp = GoodIfp();
            byte[] directory;
            using (MemoryStream stream = new MemoryStream())
            {
                BinaryWriter writer = new BinaryWriter(stream);
                WriteEntry(writer, 0, 2, "GOOD.IFP");
                WriteEntry(writer, 2, 1, "BAD.IFP");
                WriteEntry(writer, 3, 0, "EMPTY.IFP");
                writer.Flush();
                directory = stream.ToArray();
            }
            byte[] image = new byte[ImgDirectory.SectorSize * 4];
            Buffer.BlockCopy(ifp, 0, image, 0, ifp.Length);
            // Not an ANLF/ANPK header: the scanner must report it and keep going.
            byte[] malformed = new byte[16];
            malformed[0] = (byte)'J';
            malformed[1] = (byte)'U';
            malformed[2] = (byte)'N';
            malformed[3] = (byte)'K';
            Buffer.BlockCopy(malformed, 0, image, ImgDirectory.SectorSize * 2, malformed.Length);
            temporary.WriteBytes("MODELS/GTA3.DIR", directory);
            temporary.WriteBytes("MODELS/GTA3.IMG", image);
        }

        /// <summary>One package, one animation, a rotation-only and a translated sequence.</summary>
        private static byte[] GoodIfp()
        {
            return IfpTestData.Store(
                IfpTestData.Package("cut",
                    IfpTestData.Animation("cs_intro",
                        IfpTestData.Sequence("root", -1, "KR00",
                            IfpTestData.Frame(0.0f, 0.0f, 0.0f, 1.0f, 0.0f),
                            IfpTestData.Frame(0.0f, 0.0f, 0.0f, 1.0f, 0.5f)),
                        IfpTestData.Sequence("head", 3, "KRT0",
                            IfpTestData.TranslationFrame(0.0f, 0.0f, 0.1f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f)))));
        }

        private static string ChangeExtension(string path, string extension)
        {
            int slash = path.LastIndexOf('/');
            int dot = path.LastIndexOf('.');
            return dot > slash ? path.Substring(0, dot) + extension : path + extension;
        }

        private static void WriteEntry(BinaryWriter writer, uint offsetSectors, uint sizeSectors,
            string name)
        {
            writer.Write(offsetSectors);
            writer.Write(sizeSectors);
            byte[] bytes = Encoding.ASCII.GetBytes(name);
            writer.Write(bytes);
            writer.Write(new byte[24 - bytes.Length]);
        }

        private static int Invoke(string[] args, out string output, out string error)
        {
            StringWriter outputWriter = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
            StringWriter errorWriter = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
            int result = HeadlessApplication.Run(args, outputWriter, errorWriter);
            output = outputWriter.ToString();
            error = errorWriter.ToString();
            return result;
        }
    }
}