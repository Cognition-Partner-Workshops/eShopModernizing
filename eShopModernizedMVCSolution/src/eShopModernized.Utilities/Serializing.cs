using System.IO;
using System.Text.Json;

namespace eShopModernized.Utilities
{
    public class Serializing
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = null
        };

        public Stream Serialize<T>(T input)
        {
            var stream = new MemoryStream();
            JsonSerializer.Serialize(stream, input, SerializerOptions);
            stream.Seek(0, SeekOrigin.Begin);
            return stream;
        }

        public T Deserialize<T>(Stream stream)
        {
            stream.Seek(0, SeekOrigin.Begin);
            return JsonSerializer.Deserialize<T>(stream, SerializerOptions);
        }
    }
}
