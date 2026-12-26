using System.Runtime.CompilerServices;

namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>
/// What the personal values a context loaded said when they were decrypted, so that a save sees that one did not change
/// without decrypting it again. It may hold a text the entity no longer has, and never for longer than the entity.
/// </summary>
internal sealed class OpenedValues
{
    private readonly ConditionalWeakTable<object, List<Opened>> _entities = [];

    public void Remember(object entity, string property, string ciphertext, string plaintext) =>
        _entities.GetOrCreateValue(entity).Add(new(property, ciphertext, plaintext));

    /// <summary>
    /// Whether this ciphertext, and no other, gave this text for this property of this entity. When it is not known the
    /// answer is no, and whoever asks has to decrypt.
    /// </summary>
    public bool Gave(object entity, string property, string ciphertext, string plaintext) =>
        _entities.TryGetValue(entity, out var opened)
        && opened.Exists(one =>
            string.Equals(one.Property, property, StringComparison.Ordinal)
            && string.Equals(one.Ciphertext, ciphertext, StringComparison.Ordinal)
            && string.Equals(one.Plaintext, plaintext, StringComparison.Ordinal)
        );

    private readonly record struct Opened(string Property, string Ciphertext, string Plaintext)
    {
        /// <summary>Never the text: this one could reach a log.</summary>
        public override string ToString() => "***";
    }
}
