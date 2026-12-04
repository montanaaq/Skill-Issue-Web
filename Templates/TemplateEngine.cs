using System.Collections;
using System.Net;
using System.Reflection;
using System.Text;

namespace SkillIssue.Templates;

internal interface ITemplateData
{
    (bool Found, object? Value) ReadValue(string name);
}

internal sealed class TemplateEngine
{
    private readonly ITemplateData? _templateData;
    private readonly CancellationToken _cancellationToken;
    private readonly StringBuilder _output = new();
    private readonly HashSet<string> _activeFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, object?> _locals = [];

    private TemplateEngine(ITemplateData? templateData, CancellationToken cancellationToken)
    {
        _templateData = templateData;
        _cancellationToken = cancellationToken;
    }

    public static async Task<string> RenderAsync(
        string fileName,
        ITemplateData? templateData,
        CancellationToken cancellationToken
    )
    {
        var engine = new TemplateEngine(templateData, cancellationToken);
        await engine.RenderFileAsync(fileName);
        return engine._output.ToString();
    }

    private async Task RenderFileAsync(string fileName)
    {
        if (!TemplateSyntax.IsTemplatePath(fileName))
        {
            throw new InvalidOperationException($"Invalid template path: {fileName}");
        }

        if (!_activeFiles.Add(fileName))
        {
            throw new InvalidOperationException($"Circular include: {fileName}");
        }

        string filePath = Path.Combine(AppContext.BaseDirectory, "Templates", fileName);
        string template = await File.ReadAllTextAsync(filePath, _cancellationToken);
        var tags = TemplateSyntax.ReadTags(template, _cancellationToken);
        await RenderBlockAsync(0, true);

        _activeFiles.Remove(fileName);

        async Task<int> RenderBlockAsync(int blockStart, bool visible)
        {
            TemplateTag? openingTag = null;
            int offset = 0;
            if (blockStart > 0)
            {
                var previousTag = tags[blockStart - 1];
                openingTag = previousTag;
                offset = previousTag.Index + previousTag.Length;
            }

            var block = openingTag?.Kind;
            int index = blockStart;
            for (; index < tags.Count; index++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var tag = tags[index];

                if (visible)
                {
                    _output.Append(template, offset, tag.Index - offset);
                }

                switch (tag.Kind)
                {
                    case TemplateTagKind.Parameter when tag.Argument is not null:
                        break;

                    case TemplateTagKind.If:
                        index = await RenderIfAsync(index, visible);
                        break;

                    case TemplateTagKind.ForEach when tag.Argument is string collectionName:
                        index = await RenderLoopAsync(index, collectionName, visible);
                        break;

                    case TemplateTagKind.Else when block == TemplateTagKind.If:
                    case TemplateTagKind.EndIf
                        when block is TemplateTagKind.If or TemplateTagKind.Else:
                    case TemplateTagKind.EndForEach when block == TemplateTagKind.ForEach:
                        return index;

                    case TemplateTagKind.Include:
                        if (visible)
                        {
                            await RenderFileAsync(tag.Name);
                        }
                        break;

                    case TemplateTagKind.Variable:
                        if (visible)
                        {
                            object? value = ReadValue(tag.Name, tag);
                            string? encodedValue = WebUtility.HtmlEncode(value?.ToString());
                            _output.Append(encodedValue);
                        }
                        break;

                    default:
                        throw InvalidTag(tag);
                }

                offset = tags[index].Index + tags[index].Length;
            }

            if (openingTag is TemplateTag unclosedTag)
            {
                throw InvalidTag(unclosedTag);
            }

            _output.Append(template, offset, template.Length - offset);
            return index;
        }

        async Task<int> RenderIfAsync(int index, bool visible)
        {
            bool? condition = visible ? ReadCondition(tags[index]) : null;
            int branchEnd = await RenderBlockAsync(index + 1, condition == true);
            if (tags[branchEnd].Kind == TemplateTagKind.Else)
            {
                branchEnd = await RenderBlockAsync(branchEnd + 1, condition == false);
            }

            return branchEnd;
        }

        async Task<int> RenderLoopAsync(int index, string collectionName, bool visible)
        {
            var tag = tags[index];
            int loopBodyStart = index + 1;
            if (!visible)
            {
                return await RenderBlockAsync(loopBodyStart, false);
            }

            object? collection = ReadValue(collectionName, tag);
            if (collection is string || collection is not IEnumerable items)
            {
                throw InvalidTag(tag);
            }

            bool hadPreviousValue = _locals.TryGetValue(tag.Name, out object? previousValue);
            foreach (object? item in items)
            {
                _locals[tag.Name] = item;
                index = await RenderBlockAsync(loopBodyStart, true);
            }

            if (hadPreviousValue)
            {
                _locals[tag.Name] = previousValue;
            }
            else
            {
                _locals.Remove(tag.Name);
            }

            return index < loopBodyStart ? await RenderBlockAsync(loopBodyStart, false) : index;
        }

        bool ReadCondition(TemplateTag tag)
        {
            object? value = ReadValue(tag.Name, tag);
            if (tag.Argument is string literal)
            {
                if (value is not string text)
                {
                    throw InvalidTag(tag);
                }

                return text == literal;
            }

            if (value is not bool condition)
            {
                throw InvalidTag(tag);
            }

            return condition;
        }

        object? ReadValue(string name, TemplateTag tag)
        {
            string[] path = name.Split('.');
            if (!_locals.TryGetValue(path[0], out object? value))
            {
                var (found, parameterValue) = _templateData?.ReadValue(path[0]) ?? default;
                value = found ? parameterValue : throw InvalidTag(tag);
            }

            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            foreach (string member in path.Skip(1))
            {
                var type = value?.GetType() ?? throw InvalidTag(tag);
                var property = type.GetProperty(member, flags);
                if (
                    property?.GetMethod is { IsPublic: true }
                    && property.GetIndexParameters().Length == 0
                )
                {
                    value = property.GetValue(value);
                }
                else
                {
                    var field = type.GetField(member, flags) ?? throw InvalidTag(tag);
                    value = field.GetValue(value);
                }
            }

            return value;
        }

        InvalidOperationException InvalidTag(TemplateTag tag)
        {
            string source = template.Substring(tag.Index, tag.Length);
            return new InvalidOperationException(
                $"Invalid tag or value in {fileName} at offset {tag.Index}: {source}"
            );
        }
    }
}
