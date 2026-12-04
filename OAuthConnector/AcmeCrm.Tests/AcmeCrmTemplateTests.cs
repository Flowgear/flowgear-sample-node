using System.Text.Json;
using System.Text.Json.Nodes;
using Flowgear.Samples.AcmeCrm;
using Flowgear.Sdk;
using Flowgear.Sdk.Types;

namespace AcmeCrm.Tests;

/// <summary>
/// Retrieves every template through the Node, as the designer does, and checks its shape.
/// </summary>
[TestClass]
public sealed class AcmeCrmTemplateTests
{
    private readonly AcmeCrmNode _node = new();

    /// <summary>The Node's two template entry points, keyed by the Invoke Method they serve.</summary>
    private Dictionary<string, Func<AcmeCrmConnection, string?, IAsyncEnumerable<Template>>> TemplateMethods => new()
    {
        [nameof(AcmeCrmNode.ListContactsAsync)] = _node.GetListContactsTemplatesAsync,
        [nameof(AcmeCrmNode.UpsertContactsAsync)] = _node.GetUpsertContactsTemplatesAsync
    };

    [TestMethod]
    [DataRow(nameof(AcmeCrmNode.ListContactsAsync), AcmeCrmConstants.ALL_CONTACTS_TEMPLATE, AcmeCrmConstants.CHANGED_CONTACTS_TEMPLATE)]
    [DataRow(nameof(AcmeCrmNode.UpsertContactsAsync), AcmeCrmConstants.MATCH_ON_EMAIL_TEMPLATE, AcmeCrmConstants.MATCH_ON_EXTERNAL_ID_TEMPLATE)]
    public async Task Templates_ListSummariesWithoutDetail(string invokeMethod, string firstKey, string secondKey)
    {
        var templates = await TemplateMethods[invokeMethod](new AcmeCrmConnection(), null).ToListAsync();

        CollectionAssert.AreEqual(new[] { firstKey, secondKey }, templates.Select(template => template.Key).ToArray());
        Assert.IsTrue(templates.All(template => !string.IsNullOrEmpty(template.Name) && !string.IsNullOrEmpty(template.Description)));
        Assert.IsTrue(templates.All(template => template.Parameters is null && template.Returns is null));
    }

    [TestMethod]
    public async Task Templates_EveryDetailedTemplateHasAValidShape()
    {
        var connection = new AcmeCrmConnection { ContactFields = AcmeCrmTestConstants.CUSTOM_FIELDS_JSON };

        foreach (var (invokeMethod, getTemplates) in TemplateMethods)
        {
            foreach (var summary in await getTemplates(connection, null).ToListAsync())
            {
                var template = await getTemplates(connection, summary.Key).SingleAsync();
                var path = $"{invokeMethod}.{template.Key}";

                Assert.AreEqual(summary.Key, template.Key);
                Assert.IsTrue(template.Parameters!.ContainsKey(AcmeCrmConstants.CONNECTION_PARAMETER), path);
                Assert.IsTrue(template.Returns!.ContainsKey(AcmeCrmConstants.RESPONSE_RETURN), path);

                foreach (var (name, property) in template.Parameters.Concat(template.Returns))
                {
                    AssertPropertyTree(property, $"{path}.{name}");
                }

                var serialized = JsonNode.Parse(JsonSerializer.Serialize(template))!.AsObject();
                foreach (var section in new[] { nameof(Template.Parameters), nameof(Template.Returns) })
                {
                    foreach (var (name, property) in serialized[section]!.AsObject())
                    {
                        AssertSerializedPropertyTree(property!.AsObject(), $"{path}.{section}.{name}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public async Task ListTemplates_DescribeStandardAndCustomFieldsAndSetNoFilter()
    {
        var connection = new AcmeCrmConnection { ContactFields = AcmeCrmTestConstants.CUSTOM_FIELDS_JSON };

        var template = await _node.GetListContactsTemplatesAsync(connection, AcmeCrmConstants.CHANGED_CONTACTS_TEMPLATE).SingleAsync();

        // A List template runs as selected, so its filter has a sample but no value.
        var modifiedSince = template.Parameters![AcmeCrmConstants.MODIFIED_SINCE_PARAMETER];
        Assert.IsNotNull(modifiedSince.Sample);
        Assert.IsNull(modifiedSince.Value);

        var fields = template.Returns![AcmeCrmConstants.RESPONSE_RETURN].Properties!;
        Assert.IsTrue(fields.ContainsKey(AcmeCrmConstants.ID_FIELD));
        Assert.IsTrue(fields.ContainsKey(AcmeCrmTestConstants.CUSTOM_TEXT_FIELD));
        Assert.AreEqual(typeof(decimal).AssemblyQualifiedName, fields[AcmeCrmTestConstants.CUSTOM_NUMBER_FIELD].TypeAqn);
    }

    [TestMethod]
    [DataRow(AcmeCrmConstants.MATCH_ON_EMAIL_TEMPLATE, ContactMatchField.Email)]
    [DataRow(AcmeCrmConstants.MATCH_ON_EXTERNAL_ID_TEMPLATE, ContactMatchField.ExternalId)]
    public async Task UpsertTemplates_SetMatchOnAndMirrorTheInputInOutcomeRequest(string templateKey, ContactMatchField matchOn)
    {
        var connection = new AcmeCrmConnection { ContactFields = AcmeCrmTestConstants.CUSTOM_FIELDS_JSON };

        var template = await _node.GetUpsertContactsTemplatesAsync(connection, templateKey).SingleAsync();

        Assert.AreEqual(matchOn, template.Parameters![AcmeCrmConstants.MATCH_ON_PARAMETER].Value);

        var inputFields = template.Parameters[AcmeCrmConstants.CONTACTS_PARAMETER].Properties!;
        Assert.IsTrue(inputFields.ContainsKey(ContactSchema.GetFieldName(matchOn)));
        Assert.IsFalse(inputFields.ContainsKey(AcmeCrmConstants.ID_FIELD), "Read-only fields are not inputs.");
        Assert.IsFalse(inputFields.ContainsKey(AcmeCrmConstants.UPDATED_AT_FIELD), "Read-only fields are not inputs.");
        Assert.IsTrue(inputFields.ContainsKey(AcmeCrmTestConstants.CUSTOM_TEXT_FIELD), "Custom fields are inputs.");

        var outcome = template.Returns![AcmeCrmConstants.RESPONSE_RETURN].Properties![AcmeCrmConstants.OUTCOME_PROPERTY_NAME].Properties!;
        Assert.IsTrue(outcome.ContainsKey(AcmeCrmConstants.OUTCOME_IS_SUCCESS_PROPERTY_NAME));
        Assert.IsTrue(outcome.ContainsKey(AcmeCrmConstants.OUTCOME_MESSAGE_PROPERTY_NAME));
        CollectionAssert.AreEquivalent(
            inputFields.Keys.ToArray(),
            outcome[AcmeCrmConstants.OUTCOME_REQUEST_PROPERTY_NAME].Properties!.Keys.ToArray());
    }

    [TestMethod]
    public async Task Templates_RejectAnUnknownKey()
    {
        const string unknownKey = "nope";

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            async () => await _node.GetUpsertContactsTemplatesAsync(new AcmeCrmConnection(), unknownKey).ToListAsync());

        Assert.StartsWith(AcmeCrmConstants.FormatUnknownTemplate(unknownKey), exception.Message);
    }

    [TestMethod]
    public void Metadata_TemplatesBelongToTheirInvokeMethods()
    {
        var getTemplates = typeof(AcmeCrmNode).GetMethods()
            .Select(method => method.GetCustomAttributes(typeof(FgMethod.GetTemplatesAttribute), false).Cast<FgMethod.GetTemplatesAttribute>().SingleOrDefault())
            .Where(attribute => attribute is not null)
            .Select(attribute => attribute!.InvokeMethodName)
            .ToArray();

        CollectionAssert.AreEquivalent(TemplateMethods.Keys.ToArray(), getTemplates);
    }

    /// <summary>
    /// Containers (objects and streamed collections) describe their children and carry no sample
    /// or value; scalars carry a sample. The Connection Parameter is exempt: Flowgear fills it in.
    /// </summary>
    private static void AssertPropertyTree(Property property, string path)
    {
        var type = Type.GetType(property.TypeAqn, throwOnError: true)!;
        if (type == typeof(AcmeCrmConnection))
        {
            return;
        }

        if (type == typeof(object) || type == typeof(IAsyncEnumerable<object>))
        {
            Assert.IsNull(property.Sample, $"{path} container must not have a Sample.");
            Assert.IsNull(property.Value, $"{path} container must not have a Value.");
            Assert.IsTrue(property.Properties is { Count: > 0 }, $"{path} container must describe its children.");
            foreach (var (name, child) in property.Properties!)
            {
                AssertPropertyTree(child, $"{path}.{name}");
            }

            return;
        }

        Assert.IsNotNull(property.Sample, $"{path} scalar must have a Sample.");
        Assert.IsTrue(property.Properties is null or { Count: 0 }, $"{path} scalar must not have children.");
    }

    /// <summary>
    /// Applies the same rules to the serialized metadata the designer receives.
    /// </summary>
    private static void AssertSerializedPropertyTree(JsonObject property, string path)
    {
        var typeName = property[nameof(Property.TypeAqn)]!.GetValue<string>();
        if (typeName == typeof(AcmeCrmConnection).AssemblyQualifiedName)
        {
            return;
        }

        var children = property[nameof(Property.Properties)] as JsonObject;
        if (typeName == typeof(object).AssemblyQualifiedName || typeName == typeof(IAsyncEnumerable<object>).AssemblyQualifiedName)
        {
            Assert.IsNull(property[nameof(Property.Sample)], $"{path} serialized container Sample must be null.");
            Assert.IsNull(property[nameof(Property.Value)], $"{path} serialized container Value must be null.");
            Assert.IsTrue(children is { Count: > 0 }, $"{path} serialized container must have children.");
            foreach (var (name, child) in children!)
            {
                AssertSerializedPropertyTree(child!.AsObject(), $"{path}.{name}");
            }

            return;
        }

        Assert.IsNotNull(property[nameof(Property.Sample)], $"{path} serialized scalar must have a Sample.");
        Assert.IsFalse(property[nameof(Property.Sample)] is JsonObject or JsonArray, $"{path} serialized scalar Sample must not be structured.");
    }
}
