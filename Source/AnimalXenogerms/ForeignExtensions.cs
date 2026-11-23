using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// One other mod's gene extension, by class name so this mod needs no reference to it. Fields in effectFields
    /// act on animals; fields in neutralFields are harmless; any other field the gene sets keeps it off animals.
    /// </summary>
    public class ForeignExtensionRule
    {
        public string extensionClass;
        public List<string> effectFields = new List<string>();
        public List<string> neutralFields = new List<string>();
    }

    /// <summary>
    /// Genes from mods like Big and Small keep much of their behaviour in their own DefModExtension (race swaps,
    /// face and pregnancy changes, size curves). The vanilla-field rules can't see it, so the fields each gene sets
    /// (different from a fresh instance) are checked against the rule lists. Unknown extension classes are ignored.
    /// </summary>
    public static class ForeignExtensions
    {
        private static readonly Dictionary<Type, object> defaults = new Dictionary<Type, object>();

        public static bool AllSafe(GeneDef gene, AnimalGeneRulesDef rules)
        {
            foreach ((ForeignExtensionRule rule, DefModExtension ext) in Matches(gene, rules))
            {
                foreach (FieldInfo field in SetFields(ext))
                {
                    if (!rule.effectFields.Contains(field.Name) && !rule.neutralFields.Contains(field.Name))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public static bool AnyEffect(GeneDef gene, AnimalGeneRulesDef rules)
        {
            foreach ((ForeignExtensionRule rule, DefModExtension ext) in Matches(gene, rules))
            {
                foreach (FieldInfo field in SetFields(ext))
                {
                    if (rule.effectFields.Contains(field.Name))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Names of the fields a gene sets in other mods' extensions, for the debug table.</summary>
        public static IEnumerable<string> UnsafeFields(GeneDef gene, AnimalGeneRulesDef rules)
        {
            foreach ((ForeignExtensionRule rule, DefModExtension ext) in Matches(gene, rules))
            {
                foreach (FieldInfo field in SetFields(ext))
                {
                    if (!rule.effectFields.Contains(field.Name) && !rule.neutralFields.Contains(field.Name))
                    {
                        yield return field.Name;
                    }
                }
            }
        }

        private static IEnumerable<(ForeignExtensionRule, DefModExtension)> Matches(GeneDef gene, AnimalGeneRulesDef rules)
        {
            if (gene.modExtensions == null || rules.foreignExtensions.NullOrEmpty())
            {
                yield break;
            }
            foreach (DefModExtension ext in gene.modExtensions)
            {
                foreach (ForeignExtensionRule rule in rules.foreignExtensions)
                {
                    if (ext.GetType().FullName == rule.extensionClass)
                    {
                        yield return (rule, ext);
                    }
                }
            }
        }

        private static IEnumerable<FieldInfo> SetFields(DefModExtension ext)
        {
            Type type = ext.GetType();
            if (!defaults.TryGetValue(type, out object fresh))
            {
                fresh = Activator.CreateInstance(type);
                defaults[type] = fresh;
            }
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!SameAsDefault(field.GetValue(ext), field.GetValue(fresh)))
                {
                    yield return field;
                }
            }
        }

        private static bool SameAsDefault(object value, object fresh, int depth = 0)
        {
            if (Equals(value, fresh))
            {
                return true;
            }
            // An empty list counts as unset.
            if (IsEmpty(value) && IsEmpty(fresh))
            {
                return true;
            }
            // Fields that default to a settings object (e.g. new BodyTypesPerGender()): unset if its fields are.
            if (value == null || fresh == null || value.GetType() != fresh.GetType() || depth >= 3
                || value is ICollection || value is string || value.GetType().IsPrimitive || value is Def)
            {
                return false;
            }
            foreach (FieldInfo field in value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!SameAsDefault(field.GetValue(value), field.GetValue(fresh), depth + 1))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsEmpty(object value) => value == null || value is ICollection { Count: 0 };
    }
}
