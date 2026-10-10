using System.Text.Json.Nodes;
using Vitals.Api.Hosting;

namespace Vitals.Api.Tests;

public class BuildTimeDocumentTests
{
    [Fact]
    public void The_build_writes_the_openapi_document()
    {
        var document = Document().ToJsonString();

        Assert.Contains("\"/api/v1/auth/login\"", document, StringComparison.Ordinal);
        Assert.Contains("\"/api/v1/users/{id}/reset-password\"", document, StringComparison.Ordinal);
    }

    [Fact]
    public void Creating_a_user_answers_201_with_the_user_and_any_password_made_for_them()
    {
        var created = Response("/api/v1/users", "post", "201");

        Assert.Equal("#/components/schemas/CreatedUserResponse", created["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>());
        Assert.Null(Responses("/api/v1/users", "post")["200"]);
    }

    [Fact]
    public void A_password_reset_answers_200_with_any_password_made()
    {
        var reset = Response("/api/v1/users/{id}/reset-password", "post", "200");

        Assert.Equal("#/components/schemas/PasswordResetResponse", reset["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>());
        Assert.Null(Responses("/api/v1/users/{id}/reset-password", "post")["204"]);
    }

    [Theory]
    [InlineData("/api/v1/me/password", "post", "204")]
    [InlineData("/api/v1/auth/logout", "post", "204")]
    [InlineData("/api/v1/auth/antiforgery", "get", "204")]
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", "204")]
    [InlineData("/api/v1/links/{id}", "delete", "204")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "put", "204")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "delete", "204")]
    [InlineData("/api/v1/attachments/{id}", "delete", "204")]
    public void Operations_without_a_body_answer_204(string path, string method, string status)
    {
        var responses = Responses(path, method);

        Assert.NotNull(responses[status]);
        Assert.Null(responses["200"]);
    }

    [Theory]
    [InlineData("/api/v1/users", "get", "#/components/schemas/UserListResponse")]
    [InlineData("/api/v1/users/by-name/{userName}", "get", "#/components/schemas/UserDetail")]
    [InlineData("/api/v1/users/{id}", "get", "#/components/schemas/UserSummary")]
    [InlineData("/api/v1/users/{id}", "put", "#/components/schemas/UserSummary")]
    [InlineData("/api/v1/me", "get", "#/components/schemas/MeResponse")]
    [InlineData("/api/v1/auth/login", "post", "#/components/schemas/MeResponse")]
    [InlineData("/api/v1/health", "get", "#/components/schemas/HealthResponse")]
    [InlineData("/api/v1/systems", "get", "#/components/schemas/PagedResultOfSystemListItemResponse")]
    [InlineData("/api/v1/systems/{id}", "get", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/systems/{id}", "put", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/systems/{id}", "delete", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/records/{id}/restore", "post", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/components/{id}", "get", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/components/{id}", "put", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/components/{id}", "delete", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/components/{id}/move", "post", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/templates/{id}", "get", "#/components/schemas/TemplateResponse")]
    [InlineData("/api/v1/templates/{id}", "put", "#/components/schemas/TemplateResponse")]
    [InlineData("/api/v1/templates/{id}", "delete", "#/components/schemas/TemplateSummaryResponse")]
    [InlineData("/api/v1/templates/{id}/versions/{version}", "get", "#/components/schemas/TemplateVersionResponse")]
    [InlineData("/api/v1/records/{id}/upgrade-template", "post", "#/components/schemas/UpgradeTemplateResponse")]
    [InlineData("/api/v1/knowledge-entries/{id}", "get", "#/components/schemas/KnowledgeEntryResponse")]
    [InlineData("/api/v1/knowledge-entries/{id}", "put", "#/components/schemas/KnowledgeEntryResponse")]
    [InlineData("/api/v1/lookups/{category}", "get", "#/components/schemas/LookupListResponse")]
    [InlineData("/api/v1/lookups/{category}", "put", "#/components/schemas/LookupListResponse")]
    [InlineData("/api/v1/settings", "get", "#/components/schemas/SettingsResponse")]
    [InlineData("/api/v1/settings", "put", "#/components/schemas/SettingsResponse")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}/reveal", "post", "#/components/schemas/RevealedSecretResponse")]
    [InlineData("/api/v1/records/{recordId}/audit", "get", "#/components/schemas/PagedResultOfAuditEventResponse")]
    [InlineData("/api/v1/audit", "get", "#/components/schemas/PagedResultOfAuditEventResponse")]
    [InlineData("/api/v1/audit/saves", "get", "#/components/schemas/AuditSavesResponse")]
    [InlineData("/api/v1/records/{recordId}/history", "get", "#/components/schemas/RecordHistoryResponse")]
    [InlineData("/api/v1/audit/retention", "get", "#/components/schemas/AuditRetentionResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
    {
        var ok = Response(path, method, "200");

        Assert.Equal(schema, ok["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void Preferences_and_field_types_describe_their_json()
    {
        Assert.NotNull(Response("/api/v1/me/preferences", "get", "200")["content"]!["application/json"]);
        Assert.NotNull(Response("/api/v1/me/preferences", "put", "200")["content"]!["application/json"]);
        Assert.Equal("array", Response("/api/v1/field-types", "get", "200")["content"]!["application/json"]!["schema"]!["type"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("/api/v1/users", "post", new[] { "400", "401", "403", "409", "429" })]
    [InlineData("/api/v1/users/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/users/{id}/reset-password", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/users/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/users", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/me/preferences", "put", new[] { "400", "401", "403", "404", "429" })]
    [InlineData("/api/v1/me", "get", new[] { "401", "403" })]
    [InlineData("/api/v1/auth/login", "post", new[] { "400", "401", "429" })]
    [InlineData("/api/v1/auth/logout", "post", new[] { "400", "401", "403", "429" })]
    [InlineData("/api/v1/systems", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/systems", "post", new[] { "400", "401", "403", "409", "429" })]
    [InlineData("/api/v1/systems/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/systems/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/systems/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{id}/restore", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/systems/{systemId}/components", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/systems/{systemId}/components", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/components/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/components/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/components/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/components/{id}/move", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/templates", "get", new[] { "401", "403" })]
    [InlineData("/api/v1/templates", "post", new[] { "400", "401", "403", "409", "429" })]
    [InlineData("/api/v1/templates/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/templates/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/templates/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/templates/{id}/versions/{version}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{id}/upgrade-template", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/knowledge-entries/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/knowledge-entries/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/reviews", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/reviews", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/links", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/links", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/links/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/lookups/{category}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/lookups/{category}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/settings", "get", new[] { "401", "403" })]
    [InlineData("/api/v1/settings", "put", new[] { "400", "401", "403", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}/reveal", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/audit", "get", new[] { "400", "401", "403", "404" })]
    [InlineData("/api/v1/audit", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/audit/saves", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/audit/export.csv", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/records/{recordId}/history", "get", new[] { "400", "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/attachments", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/attachments", "post", new[] { "400", "401", "403", "404", "409", "413", "415", "429" })]
    [InlineData("/api/v1/attachments/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/attachments/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    public void Operations_list_the_problems_they_can_answer(string path, string method, string[] statuses)
    {
        var responses = Responses(path, method);

        Assert.All(statuses, status => Assert.True(responses[status] is not null, $"{method} {path} does not list {status}."));
    }

    [Fact]
    public void Validation_problems_use_the_validation_schema_and_other_problems_the_plain_one()
    {
        Assert.Equal(
            "#/components/schemas/HttpValidationProblemDetails",
            Response("/api/v1/users", "post", "400")["content"]!["application/problem+json"]!["schema"]!["$ref"]!.GetValue<string>());
        Assert.Equal(
            "#/components/schemas/ProblemDetails",
            Response("/api/v1/users/{id}", "get", "404")["content"]!["application/problem+json"]!["schema"]!["$ref"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("/api/v1/systems/{id}", "put")]
    [InlineData("/api/v1/lookups/{category}", "put")]
    [InlineData("/api/v1/settings", "put")]
    [InlineData("/api/v1/templates/{id}", "put")]
    [InlineData("/api/v1/users", "post")]
    public void Every_409_uses_the_conflict_problem_schema(string path, string method)
    {
        Assert.Equal(
            "#/components/schemas/ConflictProblem",
            Response(path, method, "409")["content"]!["application/problem+json"]!["schema"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void No_409_anywhere_uses_another_schema()
    {
        var others = new List<string>();
        foreach (var (path, item) in Document()["paths"]!.AsObject())
        {
            foreach (var (method, operation) in item!.AsObject())
            {
                var schema = operation!["responses"]?["409"]?["content"]?["application/problem+json"]?["schema"]?["$ref"]?.GetValue<string>();
                if (operation["responses"]?["409"] is not null && schema != "#/components/schemas/ConflictProblem")
                {
                    others.Add($"{method} {path}");
                }
            }
        }

        Assert.Empty(others);
    }

    [Fact]
    public void The_conflict_problem_has_the_problem_members_and_the_optional_stamp_and_version()
    {
        var conflict = Schema("ConflictProblem");
        var properties = conflict["properties"]!.AsObject();

        Assert.All(new[] { "type", "title", "status", "detail", "instance" }, member => Assert.True(properties.ContainsKey(member), member));
        Assert.Equal("uuid", properties["currentConcurrencyStamp"]!["format"]!.GetValue<string>());
        Assert.Equal("string", properties["currentConcurrencyStamp"]!["type"]!.GetValue<string>());
        Assert.Equal("integer", properties["currentVersion"]!["type"]!.GetValue<string>());
        Assert.Equal("int64", properties["currentVersion"]!["format"]!.GetValue<string>());
        Assert.Null(conflict["required"]);
        Assert.True(conflict["additionalProperties"] is not null);
    }

    [Theory]
    [InlineData("ProblemDetails")]
    [InlineData("HttpValidationProblemDetails")]
    public void Problem_schemas_allow_the_extra_members_the_framework_adds(string schema)
    {
        var additional = Schema(schema)["additionalProperties"];

        Assert.NotNull(additional);
        Assert.False(additional is JsonValue value && value.TryGetValue<bool>(out var allowed) && !allowed, $"{schema} forbids extra members.");
    }

    [Theory]
    [InlineData("/api/v1/audit")]
    [InlineData("/api/v1/audit/saves")]
    [InlineData("/api/v1/records/{recordId}/audit")]
    public void The_audit_endpoints_describe_the_shape_of_changes(string path)
    {
        var description = Document()["paths"]![path]!["get"]!["description"]!.GetValue<string>();

        Assert.All(
            new[] { "changes", "old", "new", "{redacted:true}", "document", "values", "extraFields", "extraSections", "fieldKey", "itemId", "name" },
            term => Assert.Contains(term, description, StringComparison.Ordinal));
    }

    [Fact]
    public void The_audit_filters_list_the_values_they_accept()
    {
        Assert.Equal(
            new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export", "publish", "link", "unlink", "signIn", "signInRefused", "signOut", "wrongPassword", "lockout", "prune" },
            QueryParameter("action")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "TemplateDraft", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole", "BulkExport", "ReminderAcknowledgement", "SignIn", "AuditLog" },
            QueryParameter("entityType")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal("string", QueryParameter("action")["schema"]!["type"]!.GetValue<string>());
        Assert.Equal("string", QueryParameter("entityType")["schema"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void The_searchs_kind_filter_lists_the_kinds_of_hit()
    {
        var kind = Document()["paths"]!["/api/v1/search"]!["get"]!["parameters"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == "kind")!;

        Assert.Equal("array", kind["schema"]!["type"]!.GetValue<string>());
        Assert.Equal(
            new[] { "system", "component", "field", "knowledgeEntry", "attachment" },
            kind["schema"]!["items"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
    }

    [Fact]
    public void The_audit_logs_filters_list_the_areas_people_and_actions_they_accept()
    {
        Assert.Equal(new[] { "records", "templates", "users", "lookups", "settings", "signIn", "exports" }, QueryParameter("area", "/api/v1/audit/saves")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(new[] { "automatic", "noAccount" }, QueryParameter("who", "/api/v1/audit/saves")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal("array", QueryParameter("action", "/api/v1/audit/saves")["schema"]!["type"]!.GetValue<string>());
        Assert.Equal("array", QueryParameter("action", "/api/v1/audit/export.csv")["schema"]!["type"]!.GetValue<string>());
        Assert.NotNull(Response("/api/v1/audit/export.csv", "get", "200")["content"]!["text/csv"]);
        Assert.Contains("wrongPassword", QueryParameter("action", "/api/v1/audit/saves")["schema"]!["items"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(new[] { "records", "templates", "users", "lookups", "settings", "signIn", "exports" }, QueryParameter("area")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(
            new[] { "record", "components", "knowledge", "attachments", "links", "reviews", "secrets", "exports" },
            QueryParameter("kind", "/api/v1/records/{recordId}/history")["schema"]!["items"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
    }

    private static JsonNode QueryParameter(string name, string path = "/api/v1/audit") =>
        Document()["paths"]![path]!["get"]!["parameters"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == name)!;

    [Fact]
    public void Free_form_json_objects_allow_properties_of_any_type()
    {
        var jsonObject = Schema("JsonObject");

        Assert.Equal("object", jsonObject["type"]!.GetValue<string>());
        var additional = jsonObject["additionalProperties"];
        Assert.NotNull(additional);
        Assert.Empty(additional!.AsObject());
    }

    [Fact]
    public void Every_enum_schema_declares_type_string()
    {
        var enums = Document()["components"]!["schemas"]!.AsObject().Where(s => s.Value!["enum"] is not null).ToList();

        Assert.NotEmpty(enums);
        Assert.All(enums, s => Assert.Equal("string", s.Value!["type"]?.ToString()));
    }

    [Fact]
    public void Definition_members_the_server_always_sends_are_required_in_responses_and_optional_in_requests()
    {
        string[] Required(string schema) => Schema(schema)["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();

        Assert.Equal(new[] { "key", "section", "label", "type", "settings", "help", "required", "order", "pinned" }.Order(), Required("FieldDefinitionResponse").Order());
        Assert.Equal(new[] { "key", "title", "order" }.Order(), Required("SectionDefinitionResponse").Order());
        Assert.Equal(new[] { "key", "section", "label", "type" }.Order(), Required("FieldDefinition").Order());
        Assert.Equal(new[] { "key", "title" }.Order(), Required("SectionDefinition").Order());
        Assert.Equal("#/components/schemas/FieldDefinitionResponse", Schema("TemplateResponse")["properties"]!["fields"]!["items"]!["$ref"]!.GetValue<string>());
        Assert.Equal("#/components/schemas/FieldDefinitionResponse", Schema("RecordResponse")["properties"]!["extraFields"]!["items"]!["$ref"]!.GetValue<string>());
        Assert.Equal("#/components/schemas/FieldDefinition", Schema("UpdateTemplateRequest")["properties"]!["fields"]!["items"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void Reads_do_not_claim_the_antiforgery_400_or_the_rate_limit()
    {
        var responses = Responses("/api/v1/me", "get");

        Assert.Null(responses["400"]);
        Assert.Null(responses["429"]);
    }

    [Fact]
    public void Open_operations_do_not_claim_401_or_403()
    {
        var responses = Responses("/api/v1/health", "get");

        Assert.Null(responses["401"]);
        Assert.Null(responses["403"]);
    }

    [Fact]
    public void The_sign_in_cookie_is_a_security_scheme_that_protected_operations_use()
    {
        var scheme = Document()["components"]!["securitySchemes"]!["VITALS.Auth"]!;
        var users = Document()["paths"]!["/api/v1/users"]!["get"]!;
        var health = Document()["paths"]!["/api/v1/health"]!["get"]!;

        Assert.Equal("apiKey", scheme["type"]!.GetValue<string>());
        Assert.Equal("cookie", scheme["in"]!.GetValue<string>());
        Assert.Equal("VITALS.Auth", scheme["name"]!.GetValue<string>());
        Assert.NotNull(users["security"]!.AsArray().Single()!["VITALS.Auth"]);
        Assert.True(health["security"] is null || health["security"]!.AsArray().Count == 0 || health["security"]!.AsArray().Single()!.AsObject().Count == 0);
    }

    [Theory]
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/systems")]
    [InlineData("/api/v1/audit")]
    [InlineData("/api/v1/records/{recordId}/audit")]
    public void Paging_parameters_are_plain_integers(string path)
    {
        var paging = Document()["paths"]![path]!["get"]!["parameters"]!.AsArray()
            .Where(p => p!["name"]!.GetValue<string>() is "page" or "pageSize")
            .ToList();

        Assert.Equal(2, paging.Count);
        Assert.All(paging, p => Assert.Equal("integer", p!["schema"]!["type"]!.GetValue<string>()));
        Assert.All(paging, p => Assert.Null(p!["schema"]!["pattern"]));
    }

    [Fact]
    public void No_integer_schema_anywhere_has_a_pattern()
    {
        var withPattern = new List<string>();
        Walk(Document(), "#", withPattern);

        Assert.Empty(withPattern);

        static void Walk(JsonNode? node, string path, List<string> found)
        {
            switch (node)
            {
                case JsonObject obj:
                    if (obj["type"]?.ToString() is "integer" && obj.ContainsKey("pattern"))
                    {
                        found.Add(path);
                    }

                    foreach (var (key, child) in obj)
                    {
                        Walk(child, $"{path}/{key}", found);
                    }

                    break;
                case JsonArray array:
                    for (var i = 0; i < array.Count; i++)
                    {
                        Walk(array[i], $"{path}/{i}", found);
                    }

                    break;
            }
        }
    }

    [Fact]
    public void Integers_in_bodies_are_plain_integers()
    {
        var total = Schema("UserListResponse")["properties"]!["total"]!;

        Assert.Equal("integer", total["type"]!.GetValue<string>());
        Assert.Null(total["pattern"]);
    }

    [Theory]
    [InlineData("/api/v1/users", "post", "CreatedUserResponse")]
    [InlineData("/api/v1/systems", "post", "RecordResponse")]
    [InlineData("/api/v1/systems/{systemId}/components", "post", "RecordResponse")]
    [InlineData("/api/v1/templates", "post", "TemplateResponse")]
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "post", "KnowledgeEntryResponse")]
    [InlineData("/api/v1/records/{recordId}/reviews", "post", "AddedReviewResponse")]
    [InlineData("/api/v1/records/{recordId}/links", "post", "RecordLinkResponse")]
    [InlineData("/api/v1/records/{recordId}/attachments", "post", "AttachmentResponse")]
    public void Creates_answer_201_with_their_schema(string path, string method, string schema)
    {
        var created = Response(path, method, "201");

        Assert.Equal($"#/components/schemas/{schema}", created["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>());
        Assert.Null(Responses(path, method)["200"]);
    }

    [Theory]
    [InlineData("/api/v1/field-types", "get", "FieldTypeSummary")]
    [InlineData("/api/v1/systems/{systemId}/components", "get", "ComponentNodeResponse")]
    [InlineData("/api/v1/templates", "get", "TemplateSummaryResponse")]
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "get", "KnowledgeEntryResponse")]
    [InlineData("/api/v1/records/{recordId}/reviews", "get", "ReviewResponse")]
    [InlineData("/api/v1/records/{recordId}/links", "get", "RecordLinkResponse")]
    [InlineData("/api/v1/records/{recordId}/attachments", "get", "AttachmentResponse")]
    public void Lists_name_their_item_schema(string path, string method, string schema)
    {
        var list = Response(path, method, "200")["content"]!["application/json"]!["schema"]!;

        Assert.Equal("array", list["type"]!.GetValue<string>());
        Assert.Equal($"#/components/schemas/{schema}", list["items"]!["$ref"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("CreateUserRequest", new[] { "userName", "displayName", "roles" })]
    [InlineData("ChangePasswordRequest", new[] { "currentPassword", "newPassword" })]
    [InlineData("CreateSystemRequest", new[] { "name", "templateId" })]
    [InlineData("FieldDefinition", new[] { "key", "section", "label", "type" })]
    [InlineData("SectionDefinition", new[] { "key", "title" })]
    [InlineData("UpdateSystemRequest", new[] { "name", "shortDescription", "aliases", "typeCode", "classCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp" })]
    [InlineData("CreateComponentRequest", new[] { "name", "templateId" })]
    [InlineData("UpdateComponentRequest", new[] { "name", "shortDescription", "aliases", "typeCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp" })]
    [InlineData("PlacementRequest", new[] { "parentComponentId", "sortOrder" })]
    [InlineData("MoveComponentRequest", new[] { "parentComponentId", "sortOrder", "concurrencyStamp" })]
    [InlineData("CreateTemplateRequest", new[] { "name", "appliesTo" })]
    [InlineData("UpdateTemplateRequest", new[] { "expectedVersion", "sections", "fields" })]
    [InlineData("UpgradeTemplateRequest", new[] { "concurrencyStamp" })]
    [InlineData("CreateKnowledgeEntryRequest", new[] { "title", "solution" })]
    [InlineData("UpdateKnowledgeEntryRequest", new[] { "title", "symptoms", "cause", "solution", "tags", "concurrencyStamp" })]
    [InlineData("CreateLinkRequest", new[] { "toRecordId", "linkTypeCode" })]
    [InlineData("ReplaceLookupsRequest", new[] { "values", "expectedVersion" })]
    [InlineData("LookupValueRequest", new[] { "code", "label", "sortOrder", "isActive", "reviewCycleDays", "inverseLabel" })]
    [InlineData("UpdateSettingsRequest", new[] { "defaultReviewCycleDays", "expiryReminderWindows", "organizationName", "publicAddress", "expectedVersion" })]
    [InlineData("SetSecretValueRequest", new[] { "value" })]
    public void Requests_require_exactly_the_members_a_client_must_send(string schema, string[] members)
    {
        var required = Schema(schema)["required"]!.AsArray().Select(m => m!.GetValue<string>());

        Assert.Equal(members.Order(StringComparer.Ordinal), required.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("RecordKind", new[] { "system", "component" })]
    [InlineData("FieldSource", new[] { "template", "record" })]
    [InlineData("WatchKind", new[] { "certificate", "secret", "date" })]
    [InlineData("TemplateAppliesTo", new[] { "system", "component" })]
    [InlineData("LinkDirection", new[] { "outgoing", "incoming" })]
    [InlineData("AuditAction", new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export", "publish", "link", "unlink", "signIn", "signInRefused", "signOut", "wrongPassword", "lockout", "prune" })]
    public void Enums_are_camel_case_strings(string schema, string[] values)
    {
        Assert.Equal(values, Schema(schema)["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
    }

    [Fact]
    public void An_upload_is_a_form_with_one_file_and_a_download_is_binary()
    {
        var form = Document()["paths"]!["/api/v1/records/{recordId}/attachments"]!["post"]!["requestBody"]!["content"]!["multipart/form-data"]!["schema"]!;
        var download = Response("/api/v1/attachments/{id}", "get", "200")["content"]!["application/octet-stream"]!["schema"]!;

        Assert.Equal("#/components/schemas/IFormFile", form["properties"]!["file"]!["$ref"]!.GetValue<string>());
        Assert.Equal("binary", Schema("IFormFile")["format"]!.GetValue<string>());
        Assert.Equal("binary", Schema(download["$ref"]!.GetValue<string>().Split('/')[^1])["format"]!.GetValue<string>());
    }

    [Fact]
    public void The_component_tree_refers_to_itself()
    {
        var children = Schema("ComponentNodeResponse")["properties"]!["children"]!;

        Assert.Equal("#/components/schemas/ComponentNodeResponse", children["items"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void Startup_work_runs_outside_document_generation()
    {
        Assert.False(BuildTimeDocument.IsGenerating);
    }

    private static JsonNode Document()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Vitals.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return JsonNode.Parse(File.ReadAllText(Path.Combine(root.FullName, "artifacts", "openapi", "Vitals.Api.json")))!;
    }

    private static JsonNode Schema(string name) =>
        Document()["components"]!["schemas"]![name] ?? throw new Xunit.Sdk.XunitException($"The document has no schema {name}.");

    private static JsonNode Responses(string path, string method) =>Document()["paths"]![path]![method]!["responses"]!;

    private static JsonNode Response(string path, string method, string status) =>
        Responses(path, method)[status] ?? throw new Xunit.Sdk.XunitException($"{method} {path} does not list {status}.");
}
