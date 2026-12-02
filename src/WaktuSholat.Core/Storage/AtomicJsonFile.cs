using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace WaktuSholat.Core.Storage;

internal static class AtomicJsonFile
{
    public static bool TryRead<T>(string filePath, out T? value)
    {
        value = default;
        if (!File.Exists(filePath))
        {
            return false;
        }

        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var serializer = new DataContractJsonSerializer(typeof(T));
            object? obj = serializer.ReadObject(stream);
            if (obj is T typed)
            {
                value = typed;
                return true;
            }

            return false;
        }
        catch (Exception ex) when (
            ex is IOException
            or UnauthorizedAccessException
            or SerializationException
            or XmlException
            or InvalidDataContractException
            or FormatException
            or ArgumentException)
        {
            value = default;
            return false;
        }
    }

    public static void Write<T>(string filePath, T value)
    {
        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (XmlDictionaryWriter writer = JsonReaderWriterFactory.CreateJsonWriter(
                stream,
                Encoding.UTF8,
                ownsStream: false,
                indent: false))
            {
                var serializer = new DataContractJsonSerializer(typeof(T));
                serializer.WriteObject(writer, value);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(filePath))
            {
                try
                {
                    File.Replace(tempPath, filePath, destinationBackupFileName: null, ignoreMetadataErrors: true);
                    return;
                }
                catch (Exception ex) when (
                    ex is PlatformNotSupportedException
                    or IOException
                    or UnauthorizedAccessException)
                {
                    File.Delete(filePath);
                }
            }

            File.Move(tempPath, filePath);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Ignore best-effort temp cleanup failure after primary error or move.
                }
            }
        }
    }
}
