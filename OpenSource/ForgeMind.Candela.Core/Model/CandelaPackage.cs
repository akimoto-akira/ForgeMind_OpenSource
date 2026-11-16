// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ForgeMind.Candela.Text;

namespace ForgeMind.Candela.Model;

/// <summary>
/// Weight storage format. Declared in code as an enum so an unsupported value cannot reach a package
/// manifest through a typo; the manifest stores the tag ("fp16", "int8", "int4").
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CandelaQuantization>))]
public enum CandelaQuantization
{
    /// <summary>16-bit floats.</summary>
    [JsonStringEnumMemberName("fp16")]
    Fp16,

    /// <summary>One weight per byte.</summary>
    [JsonStringEnumMemberName("int8")]
    Int8,

    /// <summary>Two weights per byte.</summary>
    [JsonStringEnumMemberName("int4")]
    Int4
}

/// <summary>Manifest tag of a quantization format ("fp16", "int8", "int4").</summary>
public static class CandelaQuantizationExtensions
{
    /// <summary>File tag written to the manifest and accepted by the command line.</summary>
    public static string ToTag(this CandelaQuantization quantization) => quantization switch
    {
        CandelaQuantization.Fp16 => "fp16",
        CandelaQuantization.Int8 => "int8",
        CandelaQuantization.Int4 => "int4",
        _ => throw new ArgumentOutOfRangeException(nameof(quantization), quantization, null)
    };

    /// <summary>Parses a manifest or command-line tag; throws on anything not in the enum.</summary>
    public static CandelaQuantization ParseTag(string tag) => tag.ToLowerInvariant() switch
    {
        "fp16" => CandelaQuantization.Fp16,
        "int8" => CandelaQuantization.Int8,
        "int4" => CandelaQuantization.Int4,
        _ => throw new ArgumentException($"unsupported quantization '{tag}' (expected fp16, int8 or int4)")
    };
}

/// <summary>
/// Architecture description stored in the package manifest. These numbers are what the runtime
/// allocates against, so a package whose architecture does not match its weights is rejected at load
/// time rather than producing garbage on the first inference.
/// </summary>
public sealed class CandelaArchitecture
{
    /// <summary>Model width.</summary>
    public int HiddenSize { get; set; }

    /// <summary>Encoder and decoder layer count.</summary>
    public int Layers { get; set; }

    /// <summary>Attention head count.</summary>
    public int Heads { get; set; }

    /// <summary>Vocabulary size the weights were trained against.</summary>
    public int VocabSize { get; set; }

    /// <summary>Maximum sequence length.</summary>
    public int MaxSequence { get; set; }

    /// <summary>
    /// Rejects shapes that cannot be built, in one place, so the trainer refuses a bad preset and the
    /// runtime refuses a bad manifest with the same rule: a head count that does not divide the hidden
    /// size has no integer head dimension, and a short sequence ceiling leaves no usable positional
    /// table.
    /// </summary>
    public void Validate()
    {
        // A vocabulary width of zero means "not decided yet" — presets carry the shape before a
        // tokenizer exists; only a negative width is meaningless.
        if (VocabSize < 0)
            throw new ArgumentException("vocabulary size cannot be negative");
        if (HiddenSize is < 8 or > 8192)
            throw new ArgumentException($"hidden size must be between 8 and 8192 (got {HiddenSize})");
        if (Layers is < 1 or > 128)
            throw new ArgumentException($"layer count must be between 1 and 128 (got {Layers})");
        if (Heads is < 1 or > 128)
            throw new ArgumentException($"head count must be between 1 and 128 (got {Heads})");
        if (HiddenSize % Heads != 0)
            throw new ArgumentException($"hidden size {HiddenSize} is not divisible by head count {Heads}");
        if (MaxSequence is < 8 or > 32768)
            throw new ArgumentException($"max sequence must be between 8 and 32768 (got {MaxSequence})");
    }

    /// <summary>Copy of this shape with a different vocabulary size, keeping every other dimension.</summary>
    public CandelaArchitecture WithVocab(int vocabSize) => new()
    {
        HiddenSize = HiddenSize,
        Layers = Layers,
        Heads = Heads,
        VocabSize = vocabSize,
        MaxSequence = MaxSequence
    };

    /// <summary>
    /// Parameter count of this architecture, and with it the size of the weights file: it must describe
    /// exactly the tensor set the trainer writes (see MiniGpt.AllWeights, which defines the file order),
    /// because the only check an opened package can make before computing is this size.
    ///   tied token/output embedding   vocab x hidden
    ///   positional table              maxSequence x hidden
    ///   final layer norm              2 x hidden
    ///   per block                     12 x hidden^2 (q, k, v, output = 4; feed-forward up and down = 8)
    ///                                 + 9 x hidden  (b1 = 4h, b2 = h, two layer norms = 4h)
    /// Heads are not counted — they only decide how the matrices are sliced.
    /// </summary>
    public long ParameterCount()
    {
        long hidden = HiddenSize;
        long embedding = (long)VocabSize * hidden;
        long perLayer = 12L * hidden * hidden + 9L * hidden;
        long positions = (long)MaxSequence * hidden;
        return embedding + positions + 2L * hidden + (long)Layers * perLayer;
    }

    /// <summary>
    /// Expected weights file size for a storage format. Both the trainer and the runtime size check
    /// go through this one definition, so a package written by one build is never rejected by the
    /// other.
    /// </summary>
    public long WeightBytes(CandelaQuantization quantization) => quantization switch
    {
        CandelaQuantization.Int4 => (ParameterCount() + 1) / 2,
        CandelaQuantization.Int8 => ParameterCount(),
        CandelaQuantization.Fp16 => ParameterCount() * 2,
        _ => throw new ArgumentOutOfRangeException(nameof(quantization), quantization, null)
    };
}

/// <summary>Package manifest on disk (<c>candela.manifest.json</c>).</summary>
public sealed class CandelaManifest
{
    /// <summary>Model family name ("Candela").</summary>
    public string Name { get; set; } = "Candela";

    /// <summary>Model version ("0.1.0").</summary>
    public string Version { get; set; } = "";

    /// <summary>Corpus tag the weights were trained on; the traceability anchor.</summary>
    public string CorpusTag { get; set; } = "";

    /// <summary>Languages the package claims to cover.</summary>
    public List<string> Languages { get; set; } = [];

    /// <summary>Weight storage format.</summary>
    public CandelaQuantization Quantization { get; set; } = CandelaQuantization.Fp16;

    /// <summary>Tokenizer file name inside the package.</summary>
    public string VocabFile { get; set; } = "vocab.json";

    /// <summary>Weights file name inside the package.</summary>
    public string WeightsFile { get; set; } = "weights.bin";

    /// <summary>Architecture parameters.</summary>
    public CandelaArchitecture Architecture { get; set; } = new();

    /// <summary>Build time, ISO-8601.</summary>
    public string CreatedAt { get; set; } = "";
}

/// <summary>
/// An opened model package directory: manifest, tokenizer and weights descriptor.
/// <para>Opening is read-only and cheap — the weights are not read into memory here. The runtime
/// decides when to map them; keeping load and map separate is what lets the plugin report a usable
/// "model present but not loaded" state instead of failing the whole host.</para>
/// </summary>
public sealed class CandelaPackage
{
    /// <summary>Manifest file name expected inside a package directory.</summary>
    public const string ManifestFileName = "candela.manifest.json";

    private CandelaPackage(string directory, CandelaManifest manifest, BpeTokenizer tokenizer,
        string weightsPath, long weightsBytes)
    {
        DirectoryPath = directory;
        Manifest = manifest;
        Tokenizer = tokenizer;
        WeightsPath = weightsPath;
        WeightsBytes = weightsBytes;
    }

    /// <summary>Package directory.</summary>
    public string DirectoryPath { get; }

    /// <summary>Package manifest.</summary>
    public CandelaManifest Manifest { get; }

    /// <summary>Tokenizer loaded from the package — the very same implementation the trainer uses.</summary>
    public BpeTokenizer Tokenizer { get; }

    /// <summary>Absolute path of the weights file.</summary>
    public string WeightsPath { get; }

    /// <summary>Weights file size in bytes.</summary>
    public long WeightsBytes { get; }

    /// <summary>
    /// Opens a package directory. Throws <see cref="FileNotFoundException"/> when the manifest or the
    /// weights are absent, and <see cref="InvalidDataException"/> when the manifest is inconsistent
    /// with what is on disk (e.g. vocabulary size mismatch).
    /// </summary>
    public static CandelaPackage Open(string directory)
    {
        string manifestPath = Path.Combine(directory, ManifestFileName);
        if (!File.Exists(manifestPath))
            throw new FileNotFoundException($"Model manifest not found: {manifestPath}", manifestPath);

        string json = File.ReadAllText(manifestPath, Encoding.UTF8);
        CandelaManifest? manifest = JsonSerializer.Deserialize<CandelaManifest>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        if (manifest == null)
            throw new InvalidDataException($"Model manifest is empty or malformed: {manifestPath}");

        string vocabPath = Path.Combine(directory, manifest.VocabFile);
        if (!File.Exists(vocabPath))
            throw new FileNotFoundException($"Tokenizer not found in package: {vocabPath}", vocabPath);

        BpeTokenizer tokenizer = BpeTokenizer.Load(vocabPath);

        if (manifest.Architecture.VocabSize != 0 && manifest.Architecture.VocabSize != tokenizer.VocabSize)
            throw new InvalidDataException(
                $"Vocabulary size mismatch: manifest says {manifest.Architecture.VocabSize}, " +
                $"tokenizer has {tokenizer.VocabSize}");

        string weightsPath = Path.Combine(directory, manifest.WeightsFile);
        if (!File.Exists(weightsPath))
            throw new FileNotFoundException($"Weights not found in package: {weightsPath}", weightsPath);

        long weightsBytes = new FileInfo(weightsPath).Length;

        // A package whose weight file does not match its declared architecture would load clean and
        // then compute on misaligned buffers, so the size is checked here, once, at the boundary.
        if (manifest.Architecture.HiddenSize > 0 && manifest.Architecture.Layers > 0)
        {
            long expectedBytes = manifest.Architecture.WeightBytes(manifest.Quantization);
            if (expectedBytes != weightsBytes)
                throw new InvalidDataException(
                    $"Weights size mismatch: manifest architecture needs {expectedBytes} bytes " +
                    $"({manifest.Quantization}), file has {weightsBytes}");
        }

        return new CandelaPackage(directory, manifest, tokenizer, weightsPath, weightsBytes);
    }

    /// <summary>Locates a package by trying the candidate directories in order; null when none matches.</summary>
    public static CandelaPackage? FindFirst(params string[] candidateDirectories)
    {
        foreach (string candidate in candidateDirectories)
        {
            if (string.IsNullOrWhiteSpace(candidate) || !System.IO.Directory.Exists(candidate))
                continue;

            try
            {
                return Open(candidate);
            }
            catch (IOException)
            {
                // A broken candidate must not prevent trying the next one; the caller reports the
                // absence as a whole rather than a partially loaded package.
            }
            catch (InvalidDataException)
            {
                // Same as above: inconsistent package, keep probing.
            }
        }

        return null;
    }
}
