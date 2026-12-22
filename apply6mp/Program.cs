using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using LSLib.LS;
using LSLib.LS.Enums;
using LSLib.LS.Story;

namespace Apply6MP
{
    internal static class Program
    {
        // 6-Man Party mod identity (Baardvaark), copied from a real mod save
        const string ModUuid = "b08b2ea3-87ae-44a7-9e79-d131da74bef7";
        const string ModName = "6 Man Party";
        const string ModFolder = "6-Man_Party_b08b2ea3-87ae-44a7-9e79-d131da74bef7";
        const string ModMd5 = "c3626816fd0b2b495f172e50e0e72748";
        const int ModVersion = 285212672;

        // Story constants (D:EE 2.0.119.430, story v1.5/1.6)
        const uint CompMaxDbIndex = 0x18B;   // DB holding the DB_CompMax facts
        const uint LastGoalIndex = 0x113;    // goal slot of the mod's ZZZ_LastGoal
        const string LastGoalName = "ZZZ_LastGoal";
        const int PartyCap = 6;

        static int Main(string[] args)
        {
            if (args.Length < 1)
            {
                Console.WriteLine("usage: apply6mp <save.lsv> [output.lsv]");
                Console.WriteLine("  Applies 6-man party support to a Divinity: Original Sin EE save.");
                Console.WriteLine("  Output defaults to <name>_6mp.lsv next to the input.");
                return 1;
            }

            string input = Path.GetFullPath(args[0]);
            if (!File.Exists(input)) { Console.Error.WriteLine("input not found: " + input); return 2; }
            string output = args.Length > 1
                ? Path.GetFullPath(args[1])
                : Path.Combine(Path.GetDirectoryName(input),
                              Path.GetFileNameWithoutExtension(input) + "_6mp" + Path.GetExtension(input));

            string tmp = Path.Combine(Path.GetTempPath(), "apply6mp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                // 1. unpack -------------------------------------------------
                Console.WriteLine("[1/5] unpacking " + Path.GetFileName(input));
                var packager = new Packager();
                packager.UncompressPackage(input, tmp);
                string globalsLsf = Path.Combine(tmp, "globals.lsf");
                string metaLsf = Path.Combine(tmp, "meta.lsf");
                if (!File.Exists(globalsLsf) || !File.Exists(metaLsf))
                {
                    Console.Error.WriteLine("not a DOS1 savegame package (globals.lsf/meta.lsf missing)");
                    return 3;
                }

                // 2. lsf -> lsx ---------------------------------------------
                Console.WriteLine("[2/5] converting to editable LSX");
                string globalsLsx = Path.Combine(tmp, "globals.lsx");
                string metaLsx = Path.Combine(tmp, "meta.lsx");
                ResourceUtils.SaveResource(ResourceUtils.LoadResource(globalsLsf), globalsLsx,
                    ResourceFormat.LSX, FileVersion.VerChunkedCompress);
                ResourceUtils.SaveResource(ResourceUtils.LoadResource(metaLsf), metaLsx,
                    ResourceFormat.LSX, FileVersion.VerChunkedCompress);

                // 3a. meta: register the mod --------------------------------
                Console.WriteLine("[3/5] patching meta + story");
                PatchMeta(metaLsx);

                // 3b. story blob ----------------------------------------------
                string globalsText = File.ReadAllText(globalsLsx);
                const string marker = "<attribute id=\"Story\" value=\"";
                int mstart = globalsText.IndexOf(marker, StringComparison.Ordinal);
                if (mstart < 0) { Console.Error.WriteLine("Story attribute not found in globals.lsx"); return 4; }
                mstart += marker.Length;
                int mend = globalsText.IndexOf('"', mstart);
                byte[] blob = Convert.FromBase64String(globalsText.Substring(mstart, mend - mstart));
                Console.WriteLine("      story blob: " + blob.Length + " bytes");

                byte[] patched = PatchStory(blob);
                string newB64 = Convert.ToBase64String(patched);
                globalsText = globalsText.Substring(0, mstart) + newB64 + globalsText.Substring(mend);
                File.WriteAllText(globalsLsx, globalsText);

                // 4. lsx -> lsf -> lsv ----------------------------------------
                Console.WriteLine("[4/5] repacking");
                ResourceUtils.SaveResource(ResourceUtils.LoadResource(globalsLsx), globalsLsf,
                    ResourceFormat.LSF, FileVersion.VerChunkedCompress);
                ResourceUtils.SaveResource(ResourceUtils.LoadResource(metaLsx), metaLsf,
                    ResourceFormat.LSF, FileVersion.VerChunkedCompress);
                File.Delete(globalsLsx);
                File.Delete(metaLsx);

                packager.CreatePackage(output, tmp, PackageVersion.V13, CompressionMethod.LZ4, false);
                Console.WriteLine("      wrote " + output + " (" + new FileInfo(output).Length + " bytes)");

                // 5. verify ----------------------------------------------------
                Console.WriteLine("[5/5] verifying output");
                string vdir = tmp + "_verify";
                Directory.CreateDirectory(vdir);
                packager.UncompressPackage(output, vdir);
                var vres = ResourceUtils.LoadResource(Path.Combine(vdir, "globals.lsf"));
                string vlsx = Path.Combine(vdir, "globals_check.lsx");
                ResourceUtils.SaveResource(vres, vlsx, ResourceFormat.LSX, FileVersion.VerChunkedCompress);
                string vtext = File.ReadAllText(vlsx);
                int vs = vtext.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
                int ve = vtext.IndexOf('"', vs);
                byte[] vblob = Convert.FromBase64String(vtext.Substring(vs, ve - vs));
                if (Convert.ToBase64String(vblob) != newB64)
                {
                    Console.Error.WriteLine("VERIFICATION FAILED: story blob changed during repack");
                    return 5;
                }
                ResourceUtils.SaveResource(ResourceUtils.LoadResource(Path.Combine(vdir, "meta.lsf")),
                    Path.Combine(vdir, "meta_check.lsx"), ResourceFormat.LSX, FileVersion.VerChunkedCompress);
                if (!File.ReadAllText(Path.Combine(vdir, "meta_check.lsx")).Contains(ModUuid))
                {
                    Console.Error.WriteLine("VERIFICATION FAILED: mod entry missing from meta");
                    return 5;
                }
                Console.WriteLine("      OK: story blob identical after round-trip, mod entry present");
                Console.WriteLine();
                Console.WriteLine("NOTE: if this save was made with a FULL party, the game's internal");
                Console.WriteLine("'party full' event stays set until any companion is dismissed or");
                Console.WriteLine("re-recruited once (that re-evaluates the limit). Keep the 6-man mod");
                Console.WriteLine("pak enabled if you also want the goal's script available at runtime.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                return 9;
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
                try { Directory.Delete(tmp + "_verify", true); } catch { }
            }
        }

        static void PatchMeta(string metaLsx)
        {
            var doc = new XmlDocument();
            doc.Load(metaLsx);
            XmlNode firstModule = doc.SelectSingleNode("//node[@id='ModuleShortDesc']");
            bool already = doc.SelectSingleNode("//node[@id='ModuleShortDesc']//attribute[@id='UUID' and @value='" + ModUuid + "']") != null;
            if (already) { Console.WriteLine("      meta: mod entry already present"); doc.Save(metaLsx); return; }
            if (firstModule == null) { Console.Error.WriteLine("meta: no ModuleShortDesc node found"); throw new InvalidDataException("meta layout unexpected"); }

            XmlElement node = doc.CreateElement("node");
            node.SetAttribute("id", "ModuleShortDesc");
            AddAttr(doc, node, "UUID", ModUuid, "22");
            AddAttr(doc, node, "Name", ModName, "22");
            AddAttr(doc, node, "Version", ModVersion.ToString(), "4");
            AddAttr(doc, node, "MD5", ModMd5, "23");
            AddAttr(doc, node, "Folder", ModFolder, "29");
            firstModule.ParentNode.InsertBefore(node, firstModule);
            doc.Save(metaLsx);
            Console.WriteLine("      meta: added mod entry");
        }

        static void AddAttr(XmlDocument doc, XmlElement parent, string id, string value, string type)
        {
            XmlElement a = doc.CreateElement("attribute");
            a.SetAttribute("id", id);
            a.SetAttribute("value", value);
            a.SetAttribute("type", type);
            parent.AppendChild(a);
        }

        static byte[] PatchStory(byte[] blob)
        {
            var reader = new StoryReader();
            Story story;
            using (var ms = new MemoryStream(blob)) story = reader.Read(ms);

            // --- DB_CompMax fact ---
            Database db;
            if (!story.Databases.TryGetValue(CompMaxDbIndex, out db))
            {
                throw new InvalidDataException(string.Format(
                    "CompMax database 0x{0:X} not found - is this D:EE 2.0.119.430?", CompMaxDbIndex));
            }
            bool hasCap = false;
            foreach (Fact f in db.Facts)
                foreach (Value v in f.Columns)
                    if (v.TypeId == 1 && v.IntValue >= PartyCap) hasCap = true;
            if (hasCap)
            {
                Console.WriteLine("      story: CompMax already >= " + PartyCap);
            }
            else
            {
                var val = new Value { TypeId = 1, IntValue = PartyCap }; // Integer
                var fact = new Fact();
                fact.Columns = new List<Value> { val };
                db.Facts.Add(fact);
                Console.WriteLine("      story: added DB_CompMax(" + PartyCap + ")");
            }

            // --- goal instance (mirrors the mod's PartyofSix goal slot) ---
            if (story.Goals.ContainsKey(LastGoalIndex))
            {
                Console.WriteLine("      story: goal slot 0x" + LastGoalIndex.ToString("X") + " already present");
            }
            else
            {
                var goal = new Goal(story)
                {
                    Index = LastGoalIndex,
                    Name = LastGoalName,
                    SubGoalCombination = 0,
                    ParentGoals = new List<GoalReference>(),
                    SubGoals = new List<GoalReference>(),
                    InitCalls = new List<Call>(),
                    ExitCalls = new List<Call>(),
                    Unknown = 0
                };
                story.Goals.Add(LastGoalIndex, goal);
                Console.WriteLine("      story: added goal '" + LastGoalName + "'");
            }

            // --- write back and re-verify parse ---
            using (var outMs = new MemoryStream())
            {
                new StoryWriter().Write(outMs, story);
                byte[] result = outMs.ToArray();
                if (result[0] != 0 || Encoding.ASCII.GetString(result, 1, 15) != "Osiris save fil")
                    throw new InvalidDataException("written story lost its OS1 save header");
                var check = new StoryReader();
                using (var ms = new MemoryStream(result))
                {
                    Story rt = check.Read(ms);
                    if (!rt.Goals.ContainsKey(LastGoalIndex))
                        throw new InvalidDataException("round-trip lost the goal");
                    foreach (Fact f in rt.Databases[CompMaxDbIndex].Facts)
                        foreach (Value v in f.Columns)
                            if (v.TypeId == 1 && v.IntValue == PartyCap) return result;
                }
                throw new InvalidDataException("round-trip lost the CompMax fact");
            }
        }
    }
}