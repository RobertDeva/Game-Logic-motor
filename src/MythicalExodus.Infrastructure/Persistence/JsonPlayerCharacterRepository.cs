using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MythicalExodus.Application.Characters;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Versioned file-backed player-character repository. Each character is stored in
/// its own document and replaced atomically within the same directory. This adapter
/// serializes access within one process; it does not provide multi-process locking.
/// </summary>
public sealed class JsonPlayerCharacterRepository : IPlayerCharacterRepository
{
    private const int CurrentSchemaVersion = 1;
    private static readonly UTF8Encoding Utf8WithoutBom = new(false);
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly object _gate = new();
    private readonly string _directoryPath;

    public JsonPlayerCharacterRepository(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        _directoryPath = Path.GetFullPath(directoryPath);
    }

    public void Save(PlayerCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);

        lock (_gate)
        {
            Directory.CreateDirectory(_directoryPath);
            var path = GetFilePath(character.Id);
            var document = new PersistedPlayerCharacter(
                CurrentSchemaVersion,
                character.Id.Value,
                character.Class,
                character.IsActive,
                ToPersisted(character.InitialAttributes),
                ToPersisted(character.Attributes));

            Persist(path, document);
        }
    }

    public PlayerCharacter? Load(EntityId entityId)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A valid character identifier is required.", nameof(entityId));

        lock (_gate)
        {
            var path = GetFilePath(entityId);
            if (!File.Exists(path))
                return null;

            return Restore(path, entityId);
        }
    }

    public IReadOnlyList<PlayerCharacter> LoadAll()
    {
        lock (_gate)
        {
            if (!Directory.Exists(_directoryPath))
                return Array.Empty<PlayerCharacter>();

            var characters = Directory.EnumerateFiles(_directoryPath, "player-*.json")
                .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .Select(path => Restore(path, expectedId: null))
                .ToArray();

            if (characters.Select(character => character.Id).Distinct().Count() != characters.Length)
                throw new InvalidDataException("The player-character directory contains duplicate entity identities.");

            return Array.AsReadOnly(characters);
        }
    }

    public bool Delete(EntityId entityId)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A valid character identifier is required.", nameof(entityId));

        lock (_gate)
        {
            var path = GetFilePath(entityId);
            if (!File.Exists(path))
                return false;

            File.Delete(path);
            return true;
        }
    }

    private PlayerCharacter Restore(string path, EntityId? expectedId)
    {
        var json = File.ReadAllText(path, Utf8WithoutBom);
        var document = JsonSerializer.Deserialize<PersistedPlayerCharacter>(json, JsonOptions)
            ?? throw new InvalidDataException($"The player-character document '{path}' is empty or invalid.");

        if (document.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Player-character save schema {document.SchemaVersion} is unsupported; current schema is {CurrentSchemaVersion}.");
        }

        var entityId = new EntityId(document.EntityId);
        if (expectedId.HasValue && entityId != expectedId.Value)
        {
            throw new InvalidDataException(
                $"The player-character file '{path}' contains identity '{entityId}' instead of '{expectedId.Value}'.");
        }

        var initialAttributes = ToDomain(document.InitialAttributes);
        var attributes = ToDomain(document.Attributes);

        try
        {
            return PlayerCharacter.Restore(
                entityId,
                document.PlayerClass,
                initialAttributes,
                attributes,
                document.IsActive);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException(
                $"The player-character document '{path}' violates character invariants.",
                exception);
        }
    }

    private void Persist(string path, PersistedPlayerCharacter document)
    {
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var json = JsonSerializer.Serialize(document, JsonOptions);
            File.WriteAllText(temporaryPath, json, Utf8WithoutBom);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private string GetFilePath(EntityId entityId) =>
        Path.Combine(_directoryPath, $"player-{entityId.Value:N}.json");

    private static PersistedAttributes ToPersisted(CharacterAttributes attributes) =>
        new(
            attributes.Vitality,
            attributes.Strength,
            attributes.Agility,
            attributes.Endurance,
            attributes.Willpower,
            attributes.Rupture,
            attributes.Dexterity,
            attributes.Harmony);

    private static CharacterAttributes ToDomain(PersistedAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        return new CharacterAttributes(
            attributes.Vitality,
            attributes.Strength,
            attributes.Agility,
            attributes.Endurance,
            attributes.Willpower,
            attributes.Rupture,
            attributes.Dexterity,
            attributes.Harmony);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }

    private sealed record PersistedPlayerCharacter(
        int SchemaVersion,
        Guid EntityId,
        PlayerClass PlayerClass,
        bool IsActive,
        PersistedAttributes InitialAttributes,
        PersistedAttributes Attributes);

    private sealed record PersistedAttributes(
        int Vitality,
        int Strength,
        int Agility,
        int Endurance,
        int Willpower,
        int Rupture,
        int Dexterity,
        int Harmony);
}
