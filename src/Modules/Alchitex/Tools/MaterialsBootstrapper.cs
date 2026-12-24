using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vanilla_RTX_App.Core.Minecraft;
using Vanilla_RTX_App.Core.Utilities;
using Vanilla_RTX_App.Modules; // FastBitmap, TextureSetHelper
using Vanilla_RTX_App.Modules.Alchitex.Core; // MaterialEntry, MerParams, SssParams, HeightmapParams, NormalParams, RecursivePass

namespace Vanilla_RTX_App.Modules.Alchitex.Tools;

/// <summary>
/// Debug-only tool: reads every .texture_set.json in an already-fully-PBR'd pack (e.g.
/// the Cubeir's own Vanilla RTX) and reverse-derives materials.json entries from what's
/// actually baked into each MER/MERS texture, so tuning starts from real numbers instead
/// of a blank sheet.
///
/// Lives under Tools/, not Core/, since it isn't part of the generation pipeline itself -
/// it's a one-off dev utility for bootstrapping materials.json, wired to a debug-only
/// button in the Alchitex overlay.
///
/// Append-only by design: this is meant to be re-run repeatedly as the artist's ongoing
/// workflow for adding new materials over time, not a one-shot "regenerate everything"
/// tool. If the chosen output file already has an entry for a given texture name, that
/// entry is left completely untouched - only genuinely new names get written, so the
/// artist can always go straight to whatever's new after a run instead of re-diffing the
/// whole file. The output is always written back with "default" first, then every other
/// key alphabetical, so new entries land in a predictable, easy-to-locate place - and
/// because that ordering is applied to the whole set, a file that had drifted out of order
/// comes back sorted.
///
/// -- THE OUTPUT IS A FOLDER, NOT A FILE, ON PURPOSE ------------------------------------
///
/// The caller picks the folder materials.json lives in; this appends to whatever is already
/// there. Never take the path from a save-file picker: WinRT's FileSavePicker CREATES OR
/// TRUNCATES the chosen file as part of returning it, so the merge would read zero bytes, find
/// nothing to merge into, and write back only this run's entries - every hand-tuned entry gone,
/// with the tool reporting success.
///
/// Nothing here writes to disk until the merged result is complete - read fully into memory,
/// merge, sort, one write.
///
/// What gets derived per new texture, straight from the baked MER/MERS pixels:
///   - metal_min/max, emissive_min/max, roughness_min/max - the observed min/max of the
///     R/G/B channels respectively, across the texture's real-colour pixels (see
///     SampleMerRanges - it is ColorField.IsRealColorData, the same rule generation uses,
///     and the two agreeing is load-bearing rather than tidy).
///   - sss_min/max - the observed min/max of the alpha channel, but only if the texture
///     set uses metalness_emissive_roughness_subsurface (MERS). Left at (0, 0) for plain
///     MER sets (Vanilla RTX, being an existing pack, may still have MER-only entries -
///     Alchitex's own generator always produces MERS going forward, but this tool reads
///     whatever's actually there).
///   - Invisible Emission data (has its own algorithm derived from color texture + MER(s))
///
/// What's deliberately left at MaterialEntry's built-in defaults, because none of it is
/// something you can objectively reverse-engineer from a single baked texture:
///   - every invert_* flag, recursive passes, heightmap.intensity, normal.intensity/invert.
/// Every newly-derived entry is a genuine starting point meant to be hand-tuned afterwards,
/// not a finished materials.json.
/// </summary>
public static class MaterialsBootstrapper
{
    public sealed record BootstrapResult(
        int EntriesWritten, int Skipped, int Failed, int ExistingEntries, string OutputPath);

    // Only used for JsonNode.ToJsonString, which walks an already-built node tree and so
    // needs no reflection over MaterialEntry. Every call that actually (de)serializes a
    // MaterialEntry goes through AlchitexJsonContext instead - see the comment on that
    // class for why bypassing it silently breaks trimmed Release builds.
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
    };

    /// <summary>
    /// Reads every texture set under `sourcePackRoot` (root pack + any subpacks - both
    /// TextureSetHelper.ResolveTextureSets and Directory.GetFiles already recurse the
    /// whole pack) and merges newly-derived entries into `outputPath` - a full materials.json
    /// file path, built by the caller from a picked FOLDER (see the class doc for why that
    /// distinction is a bug fix rather than a preference). Existing entries are never
    /// touched, and nothing is written until the merge is complete.
    ///
    /// No backup is taken. Two things replace it, and both are better than a .bak file the
    /// developer never asked for: the merge is append-only, and LoadExistingEntries throws
    /// rather than proceeding if it can't read what's already there.
    /// </summary>
    public static BootstrapResult GenerateFromExistingPack(string sourcePackRoot, string outputPath)
    {
        if (!Directory.Exists(sourcePackRoot))
            throw new DirectoryNotFoundException($"Source pack folder not found: '{sourcePackRoot}'");

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        // Read the whole existing file into memory FIRST, and don't touch the file on disk
        // until the merged result is ready to be written in one go.
        var merged = LoadExistingEntries(outputPath);
        var existingEntries = merged.Count;

        var written = 0;
        var skipped = 0;
        var failed = 0;

        if (!merged.ContainsKey("default"))
        {
            // The fallback for anything materials.json doesn't explicitly cover - not
            // derived from the pack, just MaterialDefaults written out property by
            // property so the file is immediately valid, and readable, on its own.
            //
            // This has to be built explicitly: every MaterialEntry property is nullable, so an
            // empty entry serializes to nothing at all and the file would ship a `"default": {}`.
            merged["default"] = ToNode(BuildDefaultEntry());
            written++;
        }

        foreach (var resolved in TextureSetHelper.ResolveTextureSets(sourcePackRoot))
        {
            TextureSetHelper.LoadedTextureSet? loaded = null;
            try
            {
                loaded = TextureSetHelper.LoadTextureSet(resolved);
                if (loaded?.MerBmp == null)
                {
                    skipped++;
                    continue;
                }

                var name = ResolveTextureName(resolved);
                if (name == null)
                {
                    skipped++;
                    continue;
                }

                if (merged.ContainsKey(name))
                {
                    // Already present - either pre-existing in the file, or from an
                    // earlier texture set this same run resolved to the same name.
                    // Append-only: never overwrite an existing entry.
                    skipped++;
                    continue;
                }

                var includeSss = resolved.SetNode["metalness_emissive_roughness_subsurface"] != null;
                merged[name] = ToNode(DeriveEntry(loaded.ColorBmp, loaded.MerBmp, includeSss));
                written++;
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[ALCHITEX] MaterialsBootstrapper: failed on '{resolved.JsonFilePath}': {ex.Message}");
                failed++;
            }
            finally
            {
                loaded?.ColorBmp?.Dispose();
                loaded?.MerBmp?.Dispose();
                loaded?.NormalBmp?.Dispose();
            }
        }

        WriteOrdered(merged, outputPath);

        Trace.WriteLine($"[ALCHITEX] MaterialsBootstrapper: merged {written} new entries into {existingEntries} existing ({skipped} skipped, {failed} failed) -> '{outputPath}'.");
        return new BootstrapResult(written, skipped, failed, existingEntries, outputPath);
    }

    /// <summary>
    /// The existing file's entries, as raw JSON nodes, or empty if there is no file yet.
    ///
    /// **Nodes rather than deserialized MaterialEntry objects, deliberately.** The merge is
    /// append-only - an existing entry is never read, only kept - so there is no reason to
    /// model one, and modelling one is actively harmful: anything MaterialEntry can't
    /// represent (a hand-written field with a typo'd type, a property added in a later
    /// version, a comment-style key) would be silently normalised away or drop the whole
    /// entry. At node level every existing entry round-trips exactly as written.
    ///
    /// **Throws** if the file exists but isn't a JSON object. No backup is taken, so this is the
    /// safety net: carrying on with an empty set would rewrite the artist's whole file as just
    /// the newly derived entries, which is the one outcome worth failing loudly over.
    /// </summary>
    private static Dictionary<string, JsonNode> LoadExistingEntries(string outputPath)
    {
        var entries = new Dictionary<string, JsonNode>(StringComparer.OrdinalIgnoreCase);

        if (!File.Exists(outputPath)) return entries;

        var raw = File.ReadAllText(outputPath);
        if (string.IsNullOrWhiteSpace(raw)) return entries;

        // Comments and trailing commas, same as MaterialsConfig.Load - this file is hand
        // edited, and refusing to merge into it over a comment would be absurd. Duplicate
        // keys too, which is the reason this doesn't call JsonNode.Parse itself: that
        // parses a duplicate happily and then throws ArgumentException on the foreach
        // below, when JsonObject materialises its lazy dictionary. In a file the artist
        // appends to by hand across thousands of entries, a repeated texture name is a
        // typo to resolve last-one-wins, not a reason to abandon the merge.
        var root = MinecraftJson.ParseObject(raw)
            ?? throw new InvalidDataException($"'{outputPath}' exists but isn't a JSON object of texture names - refusing to overwrite it.");

        foreach (var property in root)
        {
            // Detached from its parent document, or it can't be re-parented on write.
            if (property.Value is not null) entries[property.Key] = property.Value.DeepClone();
        }

        Trace.WriteLine($"[ALCHITEX] MaterialsBootstrapper: merging into {entries.Count} existing entries from '{outputPath}'.");
        return entries;
    }

    private static JsonNode ToNode(MaterialEntry entry)
        => JsonSerializer.SerializeToNode(entry, AlchitexJsonContext.Default.MaterialEntry)!;

    /// <summary>
    /// Writes the merged set with "default" first, then every other key alphabetical
    /// (OrdinalIgnoreCase).
    ///
    /// This sorts the WHOLE set, existing entries included - not just the new ones - so a
    /// file that had drifted out of order (hand-appended, merged from another pack) comes
    /// back sorted for free. That is also what makes "where did my new entries go" answerable
    /// without diffing: they are wherever the alphabet puts them.
    /// </summary>
    private static void WriteOrdered(Dictionary<string, JsonNode> entries, string outputPath)
    {
        var ordered = new JsonObject();

        if (entries.TryGetValue("default", out var defaultEntry))
            ordered["default"] = defaultEntry;

        foreach (var key in entries.Keys
                     .Where(k => !string.Equals(k, "default", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
        {
            ordered[key] = entries[key];
        }

        File.WriteAllText(outputPath, ordered.ToJsonString(WriteOptions));
    }

    private static string? ResolveTextureName(TextureSetHelper.ResolvedTextureSet resolved)
    {
        if (resolved.Color.FilePath != null)
            return Path.GetFileNameWithoutExtension(resolved.Color.FilePath);

        var jsonName = Path.GetFileName(resolved.JsonFilePath);
        const string suffix = ".texture_set.json";
        return jsonName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? jsonName[..^suffix.Length]
            : null;
    }

    /// <summary>Observed min/max of one channel over whatever pixels were fed to it.
    /// <see cref="IsEmpty"/> means nothing was, which is what the fallbacks key off.</summary>
    private struct Range()
    {
        public int Min = 255;
        public int Max = 0;

        public void Add(int value)
        {
            if (value < Min) Min = value;
            if (value > Max) Max = value;
        }

        public readonly bool IsEmpty => Min > Max;
    }

    private readonly record struct MerRanges(Range Metal, Range Emissive, Range Roughness, Range Sss);

    /// <summary>
    /// Reads one texture's baked MER(S) and reports what range each channel actually
    /// occupies over the pixels that matter.
    ///
    /// **Which pixels those are is ColorField.IsRealColorData, the same rule generation
    /// uses**, and that is the point of this method rather than an incidental detail. The
    /// two have to agree: generation stretches its value domain - computed over exactly
    /// those pixels - into whatever min/max this tool wrote, so measuring over a different
    /// population than the one that will be written back describes a texture nobody has.
    ///
    /// Plain opacity (alpha == 0 -> skip) is not the same rule. It would also drop real colour
    /// under a collapsed alpha channel: grass_side's dirt is transparent so the game skips
    /// tinting it, but it is part of the block and carries its own material in the MER.
    ///
    /// The one carve-out is emissive, and it is not symmetry-breaking so much as avoiding a
    /// double count. Alpha-0 pixels that emit are the "invisible emission" trick
    /// (InvisibleEmission), and generation overwrites *only their green channel* with
    /// invisible_emission.strength after the MERS is built. Their emissive value is
    /// therefore described by that section, not by this range - and letting it in would
    /// inflate emissive_max for the visible material by however hot the hole is. It matters
    /// concretely rather than in principle: the pack this tool is pointed at is Vanilla RTX,
    /// which uses the trick constantly (spawners, torches, trial spawners). Their metal,
    /// roughness and subsurface still count, because generation writes those normally.
    ///
    /// **The pixels skipped here are exactly the pixels DeriveInvisibleEmission measures** -
    /// same "alpha 0 and green != 0" test, and both give up on the same dimension mismatch.
    /// Keep it that way. It is what makes every pixel described once and only once: if that
    /// method returns null, nothing was excluded here either, so a texture with no emission
    /// holes gets its full emissive range. There is deliberately no attempt to tell an
    /// "emission hole" from "an alpha-0 pixel that merely happens to carry green" - by the
    /// trick's own definition there is no difference, and inventing one here would put the
    /// two methods out of step.
    /// </summary>
    private static MerRanges SampleMerRanges(System.Drawing.Bitmap colorBmp, System.Drawing.Bitmap merBmp, bool includeSss)
    {
        var metal = new Range();
        var emissive = new Range();
        var roughness = new Range();
        var sss = new Range();

        // Emissive measured the other way as well, for the texture that is nothing but
        // invisible emission - better to report the holes' range than no range at all.
        var emissiveIncludingHoles = new Range();

        // A MER can legitimately be a different size from its colour texture (an animation
        // strip against a single frame, say). Without a per-pixel correspondence there is
        // no colour to filter on, so every pixel counts.
        var canFilterByColor = colorBmp.Width == merBmp.Width && colorBmp.Height == merBmp.Height;

        using var merFb = new FastBitmap(merBmp, writable: false);
        using var colorFb = canFilterByColor ? new FastBitmap(colorBmp, writable: false) : null;

        for (var y = 0; y < merBmp.Height; y++)
        {
            for (var x = 0; x < merBmp.Width; x++)
            {
                var isInvisibleEmitter = false;

                if (colorFb != null)
                {
                    var c = colorFb[x, y];
                    if (!ColorField.IsRealColorData(c)) continue;

                    isInvisibleEmitter = c.A == 0 && merFb[x, y].G != 0;
                }

                var p = merFb[x, y];

                metal.Add(p.R);
                roughness.Add(p.B);
                if (includeSss) sss.Add(p.A);

                emissiveIncludingHoles.Add(p.G);
                if (!isInvisibleEmitter) emissive.Add(p.G);
            }
        }

        // Every pixel filtered out - a colour texture that is entirely padding. Re-scan
        // unfiltered rather than emitting a degenerate all-zero entry.
        if (metal.IsEmpty && canFilterByColor)
            return SampleMerRanges(colorBmp, merBmp: merBmp, includeSss: includeSss, ignoreColor: true);

        if (emissive.IsEmpty) emissive = emissiveIncludingHoles;

        return new MerRanges(metal, emissive, roughness, sss);
    }

    /// <summary>The unfiltered re-scan, reached only when the colour texture excluded every
    /// pixel. Separate overload rather than a flag on the main path so the filtered case
    /// stays the thing you read.</summary>
    private static MerRanges SampleMerRanges(
        System.Drawing.Bitmap colorBmp, System.Drawing.Bitmap merBmp, bool includeSss, bool ignoreColor)
    {
        var metal = new Range();
        var emissive = new Range();
        var roughness = new Range();
        var sss = new Range();

        using var merFb = new FastBitmap(merBmp, writable: false);

        for (var y = 0; y < merBmp.Height; y++)
        {
            for (var x = 0; x < merBmp.Width; x++)
            {
                var p = merFb[x, y];
                metal.Add(p.R);
                emissive.Add(p.G);
                roughness.Add(p.B);
                if (includeSss) sss.Add(p.A);
            }
        }

        return new MerRanges(metal, emissive, roughness, sss);
    }

    private static MaterialEntry DeriveEntry(System.Drawing.Bitmap colorBmp, System.Drawing.Bitmap merBmp, bool includeSss)
    {
        var (metal, emissive, roughness, sss) = SampleMerRanges(colorBmp, merBmp, includeSss);

        var minR = metal.Min; var maxR = metal.Max;
        var minG = emissive.Min; var maxG = emissive.Max;
        var minB = roughness.Min; var maxB = roughness.Max;
        var minA = sss.Min; var maxA = sss.Max;

        // Every property is written explicitly, including the ones this tool can't derive
        // and simply fills with the built-in default. materials.json properties are all
        // optional and fall back per-property (see MaterialsConfig), so a sparse entry
        // would work fine - but the artist's job here is to open a new entry and adjust it,
        // and adding a missing property by hand costs far more than editing one that's
        // already sitting there with a sensible value in it.
        return new MaterialEntry
        {
            Mer = new MerParams
            {
                MetalMin = minR,
                MetalMax = maxR,
                EmissiveMin = minG,
                EmissiveMax = maxG,
                RoughnessMin = minB,
                RoughnessMax = maxB,

                // Not derivable from a baked texture - a map that renders inverted in game
                // looks identical to a correct one in the pixels. Defaults, for editing.
                InvertMetal = MaterialDefaults.InvertMetal,
                InvertEmissive = MaterialDefaults.InvertEmissive,
                InvertRoughness = MaterialDefaults.InvertRoughness,
            },
            Sss = new SssParams
            {
                Min = includeSss ? minA : MaterialDefaults.SssMin,
                Max = includeSss ? maxA : MaterialDefaults.SssMax,
                Invert = MaterialDefaults.SssInvert,
            },
            Recursive = new List<RecursivePass>(),
            InvisibleEmission = DeriveInvisibleEmission(colorBmp, merBmp),
            Heightmap = new HeightmapParams
            {
                Intensity = MaterialDefaults.HeightmapIntensity,
                Invert = MaterialDefaults.HeightmapInvert,
            },
            Normal = new NormalParams
            {
                Intensity = MaterialDefaults.NormalIntensity,
                Invert = MaterialDefaults.NormalInvert,
            },
        };
    }

    /// <summary>
    /// Detects and measures the "invisible emission" trick (see InvisibleEmissionParams) in
    /// a pack that already uses it, which is the only way these two numbers can be known -
    /// nothing about a texture says "this hole should glow orange" except an artist having
    /// already decided that once.
    ///
    /// Detection is simply: does any pixel that is fully transparent in the colour texture
    /// carry emissive in the MERS? If a pack didn't use the trick, no such pixel exists and
    /// this returns null so the section is omitted entirely.
    ///
    /// Both values are averaged over the alpha-0 pixels **that actually emit**, not over
    /// every alpha-0 pixel. That's a deliberate departure from the plainest reading of
    /// "average the transparent pixels", and it matters on real textures: transparent
    /// regions are usually part lit hole and part ordinary padding, and padding is normally
    /// flat black. Including it would drag the colour toward black (which emits nothing at
    /// all, since emitted light is albedo x emissive) and halve the strength for no reason.
    /// Generation applies one uniform strength to every alpha-0 pixel, so what's wanted here
    /// is the level the artist chose for the lit part, not that level diluted by how much of
    /// the texture happened to be padding.
    ///
    /// Requires matching dimensions - a MERS at a different resolution than its colour
    /// texture can't be compared pixel for pixel, and guessing a correspondence would be
    /// worse than skipping.
    /// </summary>
    private static InvisibleEmissionParams? DeriveInvisibleEmission(
        System.Drawing.Bitmap colorBmp,
        System.Drawing.Bitmap merBmp)
    {
        if (colorBmp.Width != merBmp.Width || colorBmp.Height != merBmp.Height) return null;

        long sumR = 0, sumG = 0, sumB = 0, sumEmissive = 0, count = 0;

        using (var colorFb = new FastBitmap(colorBmp, writable: false))
        using (var merFb = new FastBitmap(merBmp, writable: false))
        {
            for (var y = 0; y < merBmp.Height; y++)
            {
                for (var x = 0; x < merBmp.Width; x++)
                {
                    var c = colorFb[x, y];
                    if (c.A != 0) continue;

                    // Padding is not a light. A fully-transparent pixel filled with flat
                    // black or flat white is the fill an editor left in a cutout region
                    // (ColorField.IsRealColorData), and whatever its MER happens to carry
                    // there is junk nobody authored - averaging it in drags both the colour
                    // and the strength toward whatever the pack's dead space contains. An
                    // artist marking a hole to glow left real colour in it.
                    //
                    // This also keeps SampleMerRanges honest: the pixels it withholds from
                    // the emissive range are exactly the pixels measured here, and it
                    // applies the same rule before asking whether a pixel emits.
                    if (!ColorField.IsRealColorData(c)) continue;

                    // Green is emissive in MER/MERS.
                    var emissive = merFb[x, y].G;
                    if (emissive == 0) continue;

                    sumR += c.R;
                    sumG += c.G;
                    sumB += c.B;
                    sumEmissive += emissive;
                    count++;
                }
            }
        }

        if (count == 0) return null;

        var strength = (int)Math.Round(sumEmissive / (double)count);
        if (strength <= 0) return null; // rounded away to nothing - not really using it

        return new InvisibleEmissionParams
        {
            Color = new List<int>
            {
                (int)Math.Round(sumR / (double)count),
                (int)Math.Round(sumG / (double)count),
                (int)Math.Round(sumB / (double)count),
            },
            Strength = strength,
        };
    }

    /// <summary>
    /// The "default" entry, taken from <see cref="MaterialDefaults.BuildFullDefaultEntry"/>
    /// so that what a fresh file claims its fallbacks are and what the code actually falls
    /// back to are one definition rather than two that agree today.
    /// </summary>
    private static MaterialEntry BuildDefaultEntry() => MaterialDefaults.BuildFullDefaultEntry();
}
