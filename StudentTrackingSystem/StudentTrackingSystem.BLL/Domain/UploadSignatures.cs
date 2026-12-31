namespace StudentTrackingSystem.BLL.Domain
{
    /// <summary>
    /// The extension comes from whoever uploads the file, so it is a claim, not a fact. These are the
    /// first bytes each allowed type must start with, so a program renamed to .pdf (it starts with MZ)
    /// or a zip renamed to .pdf (it starts with PK) is refused before anything is stored.
    /// </summary>
    public static class UploadSignatures
    {
        /// <summary>Null when the bytes match the extension, otherwise the message to show the user.</summary>
        public static string? Problem(string extension, byte[] head)
        {
            static bool StartsWith(byte[] data, params byte[] magic) =>
                data.Length >= magic.Length && data.AsSpan(0, magic.Length).SequenceEqual(magic);

            var matches = extension.ToLowerInvariant() switch
            {
                ".pdf" => StartsWith(head, 0x25, 0x50, 0x44, 0x46, 0x2D),                              // %PDF-
                ".png" => StartsWith(head, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
                ".jpg" or ".jpeg" => StartsWith(head, 0xFF, 0xD8, 0xFF),
                ".webp" => StartsWith(head, 0x52, 0x49, 0x46, 0x46) && head.Length >= 12
                           && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50,
                ".docx" or ".xlsx" or ".pptx" => StartsWith(head, 0x50, 0x4B, 0x03, 0x04),             // a zip archive
                ".doc" or ".xls" or ".ppt" => StartsWith(head, 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1),
                ".txt" => Array.IndexOf(head, (byte)0) < 0,                                           // no binary content
                _ => false
            };

            return matches
                ? null
                : $"That file's contents are not {extension}. Save it as the right type and upload it again.";
        }
    }
}
