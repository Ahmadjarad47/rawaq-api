using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rawaq.Api.Endpoints.Operations.Teams.Common;

/// <summary>Reads a team member as a JSON string (a name) or an object <c>{ name, userId }</c>, so the body of part 08 keeps working; writes the object.</summary>
public sealed class TeamMemberInputConverter : JsonConverter<TeamMemberInput>
{
    public override TeamMemberInput? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;
            case JsonTokenType.String:
                return new TeamMemberInput(reader.GetString(), null);
            case JsonTokenType.StartObject:
                string? name = null;
                Guid? userId = null;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    if (reader.TokenType != JsonTokenType.PropertyName)
                    {
                        throw new JsonException("A team member is a name or { name, userId }.");
                    }

                    var property = reader.GetString();
                    reader.Read();
                    if (string.Equals(property, "name", StringComparison.OrdinalIgnoreCase))
                    {
                        name = reader.TokenType == JsonTokenType.Null ? null : reader.GetString();
                    }
                    else if (string.Equals(property, "userId", StringComparison.OrdinalIgnoreCase))
                    {
                        userId = reader.TokenType == JsonTokenType.Null ? null : reader.GetGuid();
                    }
                    else
                    {
                        reader.Skip();
                    }
                }

                return new TeamMemberInput(name, userId);
            default:
                throw new JsonException("A team member is a name or { name, userId }.");
        }
    }

    public override void Write(Utf8JsonWriter writer, TeamMemberInput value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("name", value.Name);
        if (value.UserId is { } id)
        {
            writer.WriteString("userId", id);
        }
        else
        {
            writer.WriteNull("userId");
        }

        writer.WriteEndObject();
    }
}
