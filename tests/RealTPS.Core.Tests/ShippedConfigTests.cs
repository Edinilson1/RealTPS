using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RealTPS.Core.Cfg;
using RealTPS.Core.Generation;
using RealTPS.Core.Hosts;
using RealTPS.Core.Materials;
using Xunit;

namespace RealTPS.Core.Tests
{
    /// <summary>Checks on the configuration that actually ships, read from the working tree.</summary>
    public class ShippedConfigTests
    {
        private static readonly string Root = FindRoot();
        private static readonly string GameData = Path.Combine(Root, "GameData", "RealTPS");

        private static string FindRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "GameData", "RealTPS")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }
            throw new InvalidOperationException("repository root not found");
        }

        private static MaterialCatalogue LoadCatalogue()
        {
            var nodes = new List<CfgNode>();
            foreach (string file in Directory.GetFiles(Path.Combine(GameData, "Materials"), "*.cfg").OrderBy(f => f, StringComparer.Ordinal))
            {
                nodes.AddRange(CfgParser.Parse(File.ReadAllText(file)).GetNodes(MaterialParser.NodeName));
            }
            return MaterialCatalogue.Load(nodes);
        }

        private static List<ShippedPart> LoadShippedParts(List<ValidationIssue> issues)
        {
            var parts = new List<ShippedPart>();
            string folder = Path.Combine(Root, ShippedPart.Folder);
            foreach (string file in Directory.Exists(folder) ? Directory.GetFiles(folder, "*.cfg", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray() : new string[0])
            {
                parts.AddRange(ShippedPart.Parse(Path.GetFileName(file), File.ReadAllText(file), issues));
            }
            return parts;
        }

        /// <summary>Every host, validated: the stock parts first, then the parts RealTPS ships (as RtpsTool orders them).</summary>
        private static List<HostDefinition> LoadHosts(MaterialCatalogue catalogue, List<ValidationIssue> issues)
        {
            var hosts = new List<HostDefinition>();
            foreach (string file in Directory.GetFiles(Path.Combine(Root, "data", "hosts"), "*.cfg").OrderBy(f => f, StringComparer.Ordinal))
            {
                foreach (CfgNode node in CfgParser.Parse(File.ReadAllText(file)).GetNodes(HostDefinition.NodeName))
                {
                    HostDefinition host = HostDefinition.Parse(node, issues);
                    Assert.NotNull(host);
                    hosts.Add(host);
                }
            }
            Dictionary<string, string> shipped = ShippedPart.Check(LoadShippedParts(issues), hosts, issues);
            foreach (HostDefinition host in hosts)
            {
                string tech;
                Compatibility.ValidateHost(host, catalogue, issues, shipped.TryGetValue(host.PartName, out tech) ? tech : null);
            }
            return hosts.Where(h => !shipped.ContainsKey(h.PartName)).Concat(hosts.Where(h => shipped.ContainsKey(h.PartName))).ToList();
        }

        private static HashSet<string> ShippedNames()
        {
            return new HashSet<string>(LoadShippedParts(new List<ValidationIssue>()).Select(p => p.Name), StringComparer.Ordinal);
        }

        private static List<TechTreeOverrides> LoadTrees(MaterialCatalogue catalogue)
        {
            string folder = Path.Combine(Root, TechTreeOverrides.Folder);
            var issues = new List<ValidationIssue>();
            List<TechTreeOverrides> trees = Directory.GetFiles(folder, "*.cfg").Where(TechTreeOverrides.IsOverrideFile).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => TechTreeOverrides.Load(Path.GetFileName(f), File.ReadAllText(f), catalogue, issues))
                .ToList();
            Assert.Empty(issues.Select(i => i.ToString()));
            return trees;
        }

        /// <summary>The enrolment patches of both generated host files (the tech tree moves of the shipped parts are left out).</summary>
        private static List<CfgNode> EnrolmentPatches()
        {
            return CfgParser.Parse(Read(GeneratedFiles.StockHosts)).Nodes
                .Concat(CfgParser.Parse(Read(GeneratedFiles.PartHosts)).Nodes.Where(n => n.GetNodes("MODULE").Count > 0))
                .ToList();
        }

        private static string Read(string relative)
        {
            return File.ReadAllText(Path.Combine(Root, relative)).Replace("\r\n", "\n");
        }

        [Fact]
        public void CatalogueAndHostsValidateWithoutIssues()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            Assert.Empty(catalogue.Issues);
            var issues = new List<ValidationIssue>();
            List<HostDefinition> hosts = LoadHosts(catalogue, issues);
            Assert.Empty(issues);
            Assert.NotEmpty(hosts);
        }

        [Fact]
        public void EveryShippedMaterialHasAPart()
        {
            // Every shipped material has a part, some of them a stock part standing
            // in for one that does not exist yet (docs/wiki/Placeholder-parts.md). Profiles without a host
            // are still supported; the fixtures test them.
            MaterialCatalogue catalogue = LoadCatalogue();
            List<HostDefinition> hosts = LoadHosts(catalogue, new List<ValidationIssue>());
            foreach (MaterialDefinition m in catalogue.Materials)
            {
                Assert.True(PatchGenerator.IsAssigned(m, hosts), "no host lists " + m.Id);
            }
        }

        [Fact]
        public void OnlyTheFictionalAndTheTheoreticalMaterialAreSpeculative()
        {
            // The README promises exactly these two to anyone who creates GameData/RealTPSNoSpeculative.
            MaterialCatalogue catalogue = LoadCatalogue();
            Assert.Equal(
                new[] { "ftps-aerogel-gen3", "intumescent-composite" },
                catalogue.Materials.Where(m => m.Speculative).Select(m => m.Id).OrderBy(id => id, StringComparer.Ordinal));
        }

        [Fact]
        public void TheWikiExampleConfigIsValid()
        {
            // docs/wiki/example.cfg documents every parameter; its materials and host must stay valid.
            CfgNode root = CfgParser.Parse(Read("docs/wiki/example.cfg"));
            MaterialCatalogue catalogue = MaterialCatalogue.Load(root.GetNodes(MaterialParser.NodeName));
            Assert.Empty(catalogue.Issues);
            Assert.Equal(new[] { "example-ablator", "example-tile" }, catalogue.Materials.Select(m => m.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());

            var issues = new List<ValidationIssue>();
            List<CfgNode> hosts = root.GetNodes(HostDefinition.NodeName).ToList();
            Assert.Single(hosts);
            HostDefinition host = HostDefinition.Parse(hosts[0], issues);
            Assert.NotNull(host);
            Compatibility.ValidateHost(host, catalogue, issues);
            Assert.Empty(issues);
            Assert.Equal(new[] { "example-ablator", "example-tile" }, host.Materials.ToArray());
        }

        [Fact]
        public void EveryFamilyHasAtLeastOneProfile()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            foreach (ConstructionType family in Enum.GetValues(typeof(ConstructionType)))
            {
                Assert.Contains(catalogue.Materials, m => m.Family == family);
            }
        }

        [Fact]
        public void GeneratedFilesAreCurrent()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            List<HostDefinition> hosts = LoadHosts(catalogue, new List<ValidationIssue>());
            Assert.Equal(PatchGenerator.Resources(catalogue), Read(GeneratedFiles.Resources));
            Assert.Equal(PatchGenerator.Upgrades(catalogue, hosts), Read(GeneratedFiles.Unlocks));
            HashSet<string> shipped = ShippedNames();
            Assert.Equal(PatchGenerator.Hosts(catalogue, hosts.Where(h => !shipped.Contains(h.PartName)).ToList()), Read(GeneratedFiles.StockHosts));
            Assert.Equal(PatchGenerator.PartHosts(catalogue, hosts.Where(h => shipped.Contains(h.PartName)).ToList(), LoadTrees(catalogue)), Read(GeneratedFiles.PartHosts));
        }

        [Fact]
        public void EveryShippedPartIsEnrolledAndHasItsBaselineWheneverItExists()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            var issues = new List<ValidationIssue>();
            List<ShippedPart> parts = LoadShippedParts(issues);
            List<HostDefinition> hosts = LoadHosts(catalogue, issues);
            Assert.Empty(issues.Select(i => i.ToString()));
            Assert.NotEmpty(parts);
            List<TechTreeOverrides> trees = LoadTrees(catalogue);
            CfgNode generated = CfgParser.Parse(Read(GeneratedFiles.PartHosts));
            foreach (ShippedPart part in parts)
            {
                HostDefinition host = Assert.Single(hosts, h => h.PartName == part.Name);
                MaterialDefinition baseline;
                Assert.True(catalogue.TryGet(host.Materials[0], out baseline));
                // The baseline needs no unlock, or unlocks on the part's own node in the stock tree...
                Assert.True(baseline.TechNode.Length == 0 || baseline.TechNode == part.TechRequired, part.Name);
                foreach (TechTreeOverrides tree in trees)
                {
                    // ...and in every other tree, where the part follows its baseline.
                    string moved = tree.Nodes.Where(e => e.Key == baseline.Id).Select(e => e.Value).SingleOrDefault();
                    CfgNode patch = generated.Nodes.SingleOrDefault(n => n.Name == "@PART[" + part.Name + "]:NEEDS[" + PatchGenerator.Needs + "&" + tree.Needs + "]:FOR[" + PatchGenerator.PassName + "]");
                    Assert.Equal(moved, patch == null ? null : patch.GetValue("@TechRequired"));
                }
            }
        }

        [Fact]
        public void AMaterialThatIsOnlyEverABaselineHasNoUnlock()
        {
            // The ADEPT fabric is the baseline of the ADEPT parts and offered nowhere else: the part brings it, and
            // an unlock would be bought for nothing.
            MaterialCatalogue catalogue = LoadCatalogue();
            List<HostDefinition> hosts = LoadHosts(catalogue, new List<ValidationIssue>());
            MaterialDefinition fabric;
            Assert.True(catalogue.TryGet("adept-carbon-fabric", out fabric));
            Assert.NotEqual(string.Empty, fabric.UpgradeId);
            Assert.True(PatchGenerator.IsAssigned(fabric, hosts));
            Assert.False(PatchGenerator.IsOption(fabric, hosts));
            Assert.DoesNotContain(fabric.UpgradeId, Read(GeneratedFiles.Unlocks));
        }

        [Fact]
        public void TheHandWrittenLocalizationIsCompleteAndItsNumbersAreCurrent()
        {
            var files = Directory.GetFiles(Path.Combine(GameData, "Localization"), "*.cfg", SearchOption.AllDirectories)
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => new KeyValuePair<string, string>(Path.GetFileName(f), File.ReadAllText(f)))
                .ToList();
            LocalizationRules.Table table = LocalizationRules.Load(files);
            Assert.Empty(table.Issues.Select(i => i.ToString()));
            Assert.Contains(LocalizationRules.ReferenceLanguage, table.Languages.Keys);
            Assert.True(table.Languages.Count >= 2, "en-us and pt-br ship");
            Assert.Empty(LocalizationRules.Check(table, LoadCatalogue()).Select(i => i.ToString()));
        }

        [Fact]
        public void TheHandWrittenTechTreeFilesMoveOnlyUnlocksAndFollowTheRules()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            string folder = Path.Combine(Root, TechTreeOverrides.Folder);
            Assert.Equal(new[] { "CommunityTechTree.cfg", "MaterialUnlocks.cfg" },
                Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal).ToArray());

            var issues = new List<ValidationIssue>();
            var trees = Directory.GetFiles(folder, "*.cfg").Where(TechTreeOverrides.IsOverrideFile)
                .Select(f => TechTreeOverrides.Load(Path.GetFileName(f), File.ReadAllText(f), catalogue, issues))
                .ToList();
            Assert.Empty(issues.Select(i => i.ToString()));
            TechTreeOverrides ctt = Assert.Single(trees);
            Assert.Equal("CommunityTechTree", ctt.Needs);

            // Every patch of the file was accepted, and each one names a real, movable unlock.
            Assert.Equal(CfgParser.Parse(Read(TechTreeOverrides.Folder + "/CommunityTechTree.cfg")).Nodes.Count, ctt.Nodes.Count);
            foreach (KeyValuePair<string, string> entry in ctt.Nodes)
            {
                MaterialDefinition m;
                Assert.True(catalogue.TryGet(entry.Key, out m));
                Assert.NotEqual(string.Empty, m.UpgradeId);
                Assert.NotEqual(m.TechNode, entry.Value);
            }
            Assert.Contains(ctt.Nodes, e => catalogue.Materials.Single(m => m.Id == e.Key).Speculative);
        }

        private static List<ValidationIssue> TreeIssues(string fileName, string text)
        {
            var issues = new List<ValidationIssue>();
            TechTreeOverrides.Load(fileName, text, LoadCatalogue(), issues);
            return issues;
        }

        private static string Patch(string upgrade, string needs, string body, string pass = "RealTPS")
        {
            return "@PARTUPGRADE[" + upgrade + "]:NEEDS[" + needs + "]:FOR[" + pass + "]\n{\n" + body + "\n}\n";
        }

        [Fact]
        public void ATechTreePatchThatBreaksARuleIsRejected()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            MaterialDefinition pica, intumescent;
            Assert.True(catalogue.TryGet("pica", out pica));
            Assert.True(catalogue.TryGet("intumescent-composite", out intumescent));
            Assert.False(pica.Speculative);
            Assert.True(intumescent.Speculative);
            const string Tree = "RealTPSRuntime&B9PartSwitch&SomeTree";

            // The accepted form, for reference.
            Assert.Empty(TreeIssues("SomeTree.cfg", Patch("RTPS_pica", Tree, "@techRequired = landing")));
            Assert.Empty(TreeIssues("SomeTree.cfg", Patch("RTPS_intumescent_composite", Tree + "&!RealTPSNoSpeculative", "@techRequired = landing")));

            string[,] bad =
            {
                { "SomeTree.cfg", Patch("RTPS_pica", Tree, "@techRequired = " + pica.TechNode), "already unlocks" },
                { "SomeTree.cfg", Patch("RTPS_cork_phenolic", Tree, "@techRequired = landing"), "no techNode" },
                { "SomeTree.cfg", Patch("RTPS_no_such_material", Tree, "@techRequired = landing"), "not the unlock" },
                { "SomeTree.cfg", Patch("RTPS_pica", "RealTPSRuntime&B9PartSwitch&OtherTree", "@techRequired = landing"), "NEEDS must be" },
                { "SomeTree.cfg", Patch("RTPS_pica", Tree + "&!RealTPSNoSpeculative", "@techRequired = landing"), "NEEDS must be" },
                { "SomeTree.cfg", Patch("RTPS_intumescent_composite", Tree, "@techRequired = landing"), "keeps !RealTPSNoSpeculative" },
                { "SomeTree.cfg", Patch("RTPS_pica", Tree, "@techRequired = landing", "OtherMod"), "FOR must be" },
                { "SomeTree.cfg", Patch("RTPS_pica", Tree, "techRequired = landing"), "one line" },
                { "SomeTree.cfg", Patch("RTPS_pica", Tree, "@techRequired = landing\n@entryCost = 1"), "one line" },
                { "SomeTree.cfg", Patch("RTPS_pica", Tree, "@techRequired = two nodes"), "not a tech node id" },
                { "SomeTree.cfg", Patch("RTPS_pica", Tree, "@techRequired = landing") + Patch("RTPS_pica", Tree, "@techRequired = survivability"), "listed twice" },
                { "SomeTree.cfg", "PARTUPGRADE\n{\nname = RTPS_pica\n}\n", "is not @PARTUPGRADE" },
                { "SomeTree.cfg", "@techRequired = landing\n" + Patch("RTPS_pica", Tree, "@techRequired = landing"), "outside a patch" },
                { "SomeTree.cfg", "// nothing yet\n", "lists no material" },
                { "Some Tree.cfg", Patch("RTPS_pica", Tree, "@techRequired = landing"), "file name" }
            };
            for (int i = 0; i < bad.GetLength(0); i++)
            {
                List<ValidationIssue> issues = TreeIssues(bad[i, 0], bad[i, 1]);
                Assert.True(issues.Any(x => x.IsError && x.ToString().Contains(bad[i, 2])),
                    "case " + i + " (" + bad[i, 2] + "): " + string.Join(" | ", issues.Select(x => x.ToString())));
            }
        }

        [Fact]
        public void OnlyTheGeneratedUnlocksAreExcludedFromTheTechTreeChecks()
        {
            Assert.False(TechTreeOverrides.IsOverrideFile("MaterialUnlocks.cfg"));
            Assert.True(TechTreeOverrides.IsOverrideFile("CommunityTechTree.cfg"));
            Assert.True(TechTreeOverrides.IsOverrideFile("SomeOtherTree.cfg"));
            Assert.False(TechTreeOverrides.IsOverrideFile("notes.txt"));
        }

        [Fact]
        public void ShippedProfilesOmitTheSchemaVersionAndTheStockUpgradesUseTheProfileNode()
        {
            foreach (string file in Directory.GetFiles(Path.Combine(GameData, "Materials"), "*.cfg"))
            {
                Assert.DoesNotContain("schemaVersion", File.ReadAllText(file));
            }
            MaterialCatalogue catalogue = LoadCatalogue();
            CfgNode upgrades = CfgParser.Parse(Read(GeneratedFiles.Unlocks));
            foreach (CfgNode node in upgrades.Nodes)
            {
                Assert.StartsWith("PARTUPGRADE", node.Name);
                MaterialDefinition m = catalogue.Materials.Single(x => x.UpgradeId == node.GetValue("name"));
                Assert.Equal(m.TechNode, node.GetValue("techRequired"));
            }
        }

        [Fact]
        public void HostPatchesEnrolNamedPartsOnlyAndNeedThePluginAndB9()
        {
            List<CfgNode> patches = CfgParser.Parse(Read(GeneratedFiles.StockHosts)).Nodes.Concat(CfgParser.Parse(Read(GeneratedFiles.PartHosts)).Nodes).ToList();
            Assert.NotEmpty(patches);
            foreach (CfgNode patch in patches)
            {
                Assert.StartsWith("@PART[", patch.Name);
                string target = patch.Name.Substring(6, patch.Name.IndexOf(']') - 6);
                Assert.DoesNotContain("*", target);
                Assert.DoesNotContain("?", target);
                Assert.DoesNotContain(",", target);
                Assert.DoesNotContain("|", target);
                Assert.DoesNotContain(":HAS[", patch.Name);
                Assert.Contains(":NEEDS[RealTPSRuntime&B9PartSwitch", patch.Name);
                Assert.Contains(":FOR[RealTPS]", patch.Name);
            }
        }

        [Fact]
        public void TheReStockPatchRenamesTheAnimationTheInflatableHostConfigures()
        {
            // ReStock renames the stock inflatable's animation; the patch must replace exactly the name the host
            // writes, or its HAS stops matching and the plugin falls back without anyone noticing.
            var issues = new List<ValidationIssue>();
            HostDefinition host = LoadHosts(LoadCatalogue(), issues).Single(h => h.PartName == "InflatableHeatShield");
            CfgNode root = CfgParser.Parse(Read("GameData/RealTPS/Patches/Compatibility/ReStock.cfg"));
            CfgNode patch = Assert.Single(root.Nodes);
            Assert.StartsWith("@PART[InflatableHeatShield]:HAS[@MODULE[ModuleAnimateGeneric]:HAS[#animationName[Inflate]]]", patch.Name);
            Assert.Contains(":NEEDS[RealTPSRuntime&B9PartSwitch&ReStock]", patch.Name);
            Assert.EndsWith(":AFTER[RealTPS]", patch.Name);
            CfgNode module = Assert.Single(patch.Nodes);
            Assert.Equal("@MODULE[" + PatchGenerator.ModuleName + "]:HAS[#deployAnimation[" + host.DeployAnimation + "]]", module.Name);
            Assert.Equal("Inflate", module.GetValue("@deployAnimation"));
        }

        [Fact]
        public void EveryHostHasOneRtpsModuleOneSwitcherAndAnUnrestrictedBaseline()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            foreach (CfgNode patch in EnrolmentPatches())
            {
                List<CfgNode> modules = patch.GetNodes("MODULE");
                CfgNode shield = modules.Single(m => m.GetValue("name") == PatchGenerator.ModuleName);
                CfgNode switcher = modules.Single(m => m.GetValue("name") == "ModuleB9PartSwitch");
                Assert.Equal(shield.GetValue("switcherModuleId"), switcher.GetValue("moduleID"));
                Assert.Equal("false", switcher.GetValue("switchInFlight"));

                List<CfgNode> subtypes = switcher.Nodes.Where(n => n.Name.StartsWith("SUBTYPE", StringComparison.Ordinal)).ToList();
                Assert.NotEmpty(subtypes);
                Assert.Equal(shield.GetValue("materialId"), subtypes[0].GetValue("name"));
                Assert.Null(subtypes[0].GetValue("upgradeRequired"));
                Assert.Equal("SUBTYPE", subtypes[0].Name);

                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (CfgNode subtype in subtypes)
                {
                    string id = subtype.GetValue("name");
                    Assert.True(names.Add(id), "duplicate subtype " + id);
                    MaterialDefinition m;
                    Assert.True(catalogue.TryGet(id, out m));
                    Assert.Equal("false", subtype.GetValue("allowSwitchInFlight"));
                    Assert.Equal(id, subtype.GetNode("MODULE").GetNode("DATA").GetValue("materialId"));
                    Assert.Equal(PatchGenerator.ModuleName, subtype.GetNode("MODULE").GetNode("IDENTIFIER").GetValue("name"));
                    Assert.Equal(m.HasConsumable, subtype.GetNode("RESOURCE") != null);
                    if (m.HasConsumable)
                    {
                        Assert.Equal(m.ConsumableResource, subtype.GetNode("RESOURCE").GetValue("name"));
                    }
                    // A speculative material must be removable by the opt-out switch, and only those.
                    Assert.Equal(m.Speculative, subtype.Name.Contains("!" + PatchGenerator.NoSpeculativeSwitch));
                }
            }
        }

        [Fact]
        public void EveryUpgradeRequirementHasAMatchingUpgradeAndViceVersa()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            CfgNode upgrades = CfgParser.Parse(Read(GeneratedFiles.Unlocks));
            var defined = new Dictionary<string, CfgNode>(StringComparer.Ordinal);
            foreach (CfgNode node in upgrades.Nodes.Where(n => n.Name.StartsWith("PARTUPGRADE", StringComparison.Ordinal)))
            {
                Assert.Contains(":NEEDS[RealTPSRuntime&B9PartSwitch", node.Name);
                Assert.StartsWith("RTPS_", node.GetValue("name"));
                Assert.False(string.IsNullOrEmpty(node.GetValue("techRequired")));
                defined.Add(node.GetValue("name"), node);
            }

            var required = new HashSet<string>(StringComparer.Ordinal);
            foreach (CfgNode patch in EnrolmentPatches())
            {
                CfgNode switcher = patch.GetNodes("MODULE").Single(m => m.GetValue("name") == "ModuleB9PartSwitch");
                foreach (CfgNode subtype in switcher.Nodes)
                {
                    string upgrade = subtype.GetValue("upgradeRequired");
                    if (upgrade == null)
                    {
                        continue;
                    }
                    required.Add(upgrade);
                    Assert.True(defined.ContainsKey(upgrade), "no PARTUPGRADE for " + upgrade);
                    // The unlock must exist exactly when the subtype exists.
                    bool subtypeSpeculative = subtype.Name.Contains("!" + PatchGenerator.NoSpeculativeSwitch);
                    bool upgradeSpeculative = defined[upgrade].Name.Contains("!" + PatchGenerator.NoSpeculativeSwitch);
                    Assert.Equal(subtypeSpeculative, upgradeSpeculative);
                }
            }
            Assert.Equal(required.OrderBy(s => s, StringComparer.Ordinal), defined.Keys.OrderBy(s => s, StringComparer.Ordinal));

            // Unassigned materials have no unlock.
            List<HostDefinition> hostList = LoadHosts(catalogue, new List<ValidationIssue>());
            foreach (MaterialDefinition m in catalogue.Materials.Where(m => !PatchGenerator.IsAssigned(m, hostList)))
            {
                Assert.False(defined.ContainsKey("RTPS_" + m.Id.Replace('-', '_')));
            }
        }

        [Fact]
        public void ResourcesAreOneKilogramPerUnitAndDoNotFlow()
        {
            CfgNode root = CfgParser.Parse(Read(GeneratedFiles.Resources));
            MaterialCatalogue catalogue = LoadCatalogue();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (CfgNode resource in root.GetNodes("RESOURCE_DEFINITION"))
            {
                Assert.True(names.Add(resource.GetValue("name")));
                Assert.StartsWith("Rtps", resource.GetValue("name"));
                Assert.Equal("0.001", resource.GetValue("density"));
                Assert.Equal("NO_FLOW", resource.GetValue("flowMode"));
                Assert.Equal("NONE", resource.GetValue("transfer"));
            }
            foreach (MaterialDefinition m in catalogue.Materials.Where(m => m.HasConsumable))
            {
                Assert.Contains(m.ConsumableResource, names);
            }
        }

        [Fact]
        public void StockRigidHostsRemoveTheStockAblatorAndCorrectTheCost()
        {
            MaterialCatalogue catalogue = LoadCatalogue();
            List<HostDefinition> hosts = LoadHosts(catalogue, new List<ValidationIssue>());
            string text = Read(GeneratedFiles.StockHosts);
            CfgNode root = CfgParser.Parse(text);
            foreach (HostDefinition host in hosts.Where(h => h.ReplacesStockAblator))
            {
                CfgNode patch = root.Nodes.Single(n => n.Name.StartsWith("@PART[" + host.PartName + "]", StringComparison.Ordinal));
                Assert.NotNull(patch.GetNode("!MODULE[ModuleAblator]"));
                Assert.NotNull(patch.GetNode("!RESOURCE[Ablator]"));
                Assert.Equal((host.StockAblator * 0.5).ToString(System.Globalization.CultureInfo.InvariantCulture), patch.GetValue("@cost -"));
            }
            Assert.DoesNotContain("@cost - =", text);
        }

        [Fact]
        public void TheShippedDifficultyPresetsStateTheBuiltInValues()
        {
            CfgNode root = CfgParser.Parse(Read("GameData/RealTPS/Difficulty/DifficultyPresets.cfg"));
            List<CfgNode> nodes = root.GetNodes(RealTPS.Core.Shield.DifficultyPresets.NodeName);
            Assert.Single(nodes);
            var shipped = RealTPS.Core.Shield.DifficultyPresets.Load(nodes);
            Assert.Empty(shipped.Issues);
            var builtIn = RealTPS.Core.Shield.DifficultyPresets.BuiltIn();
            foreach (var preset in RealTPS.Core.Shield.DifficultyPresets.Named)
            {
                Assert.True(shipped.Values(preset).SameAs(builtIn.Values(preset)), preset + " differs from the built-in values");
                // Every key is written out, so that a patch can use @key on any of them.
                CfgNode node = nodes[0].GetNodes("PRESET").Single(n => n.GetValue("name") == preset.ToString());
                Assert.Equal(10, node.Values.Count);
            }
            Assert.Equal(3, nodes[0].GetNodes("PRESET").Count);
            for (int level = 0; level < 4; level++)
            {
                Assert.Equal(builtIn.ForLevel(level), shipped.ForLevel(level));
            }

            // No preset per planet pack: the difficulty folder holds this one file.
            string folder = Path.Combine(GameData, "Difficulty");
            Assert.Equal(new[] { "DifficultyPresets.cfg" }, Directory.GetFiles(folder).Select(Path.GetFileName).ToArray());
        }
    }
}
