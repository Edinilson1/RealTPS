using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using RealTPS.Core.Cfg;
using RealTPS.Core.Hosts;
using RealTPS.Core.Materials;

namespace RealTPS.Core.Generation
{
    /// <summary>
    /// A part RealTPS ships itself (a <c>PART</c> node under <see cref="Folder"/>), as far as the host rules need it:
    /// its name and its tech node. Every such part is a host, enrolled in <c>data/hosts</c> like a stock part; what
    /// differs is that its baseline material may need an unlock, as long as the part itself unlocks on that node
    /// (<see cref="Compatibility.ValidateHost(HostDefinition, MaterialCatalogue, List{ValidationIssue}, string)"/>).
    /// </summary>
    public sealed class ShippedPart
    {
        /// <summary>Folder of the part configs, relative to the repository root.</summary>
        public const string Folder = GeneratedFiles.ModFolder + "/Parts";

        /// <summary>Internal part name (<c>name = ...</c>).</summary>
        public string Name = string.Empty;

        /// <summary>The part's <c>TechRequired</c> in the stock tree.</summary>
        public string TechRequired = string.Empty;

        /// <summary>File the part was read from, for messages.</summary>
        public string File = string.Empty;

        private static readonly Regex PartNode = new Regex(@"^PART(:NEEDS\[[^\]]*\])?$", RegexOptions.CultureInvariant);

        /// <summary>Reads every <c>PART</c> node of one config file. Patches (<c>@PART</c>) are not parts and are skipped.</summary>
        public static List<ShippedPart> Parse(string fileName, string text, List<ValidationIssue> issues)
        {
            if (issues == null)
            {
                throw new ArgumentNullException(nameof(issues));
            }
            var parts = new List<ShippedPart>();
            foreach (CfgNode node in CfgParser.Parse(text ?? string.Empty).Nodes)
            {
                if (!PartNode.IsMatch(node.Name))
                {
                    continue;
                }
                var part = new ShippedPart
                {
                    Name = (node.GetValue("name") ?? string.Empty).Trim(),
                    TechRequired = (node.GetValue("TechRequired") ?? string.Empty).Trim(),
                    File = fileName ?? string.Empty
                };
                string subject = "part '" + part.Name + "' (" + part.File + ")";
                if (part.Name.Length == 0)
                {
                    issues.Add(new ValidationIssue(true, "part in " + part.File, "has no name"));
                    continue;
                }
                if (part.TechRequired.Length == 0)
                {
                    issues.Add(new ValidationIssue(true, subject, "has no TechRequired"));
                }
                parts.Add(part);
            }
            return parts;
        }

        /// <summary>
        /// Checks the shipped parts against the hosts: each part is enrolled exactly once and is named only once.
        /// Returns the tech node of each shipped part by name, for <see cref="Compatibility.ValidateHost(HostDefinition, MaterialCatalogue, List{ValidationIssue}, string)"/>.
        /// </summary>
        public static Dictionary<string, string> Check(IList<ShippedPart> parts, IList<HostDefinition> hosts, List<ValidationIssue> issues)
        {
            var nodes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (ShippedPart part in parts)
            {
                if (nodes.ContainsKey(part.Name))
                {
                    issues.Add(new ValidationIssue(true, "part '" + part.Name + "'", "is defined twice under " + Folder));
                    continue;
                }
                nodes.Add(part.Name, part.TechRequired);
                bool enrolled = false;
                for (int i = 0; i < hosts.Count; i++)
                {
                    enrolled |= hosts[i].PartName == part.Name;
                }
                if (!enrolled)
                {
                    issues.Add(new ValidationIssue(true, "part '" + part.Name + "'", "has no RTPS_HOST in data/hosts, so it would be a heat shield with no protection"));
                }
            }
            return nodes;
        }
    }
}
