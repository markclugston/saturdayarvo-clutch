using System.Text;
using Clutch.API.Api.Endpoints;
using Clutch.API.Api.ProblemDetails;
using Microsoft.AspNetCore.Http;

namespace Clutch.API.Tests.Unit.Api;

// specs/038-close-validation-gaps/contracts/validation-errors.md "Wrong-typed and malformed bodies".
public sealed class JsonBodyTests
{
    [Fact]
    public async Task Each_typed_read_returns_a_value_of_the_right_type()
    {
        var id = Guid.NewGuid();
        var body = await ReadAsync($$"""
            {"text":"a","number":-12.5,"whole":7,"yes":true,"no":false,"id":"{{id}}",
             "items":[{"value":1},{"value":2},null]}
            """);

        Assert.Equal("a", body.Text("text"));
        Assert.Equal(-12.5m, body.Number("number"));
        Assert.Equal(7, body.WholeNumber("whole"));
        Assert.True(body.Boolean("yes"));
        Assert.False(body.Boolean("no"));
        Assert.Equal(id, body.Identifier("id"));
        var items = body.List("items", item => item?.Number("value"));
        Assert.Equal([1m, 2m, null], items!);
        Assert.False(body.HasWrongTypes);
        body.ThrowIfWrongTypes();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"text":null,"number":null,"whole":null,"yes":null,"id":null,"items":null}""")]
    public async Task Missing_and_null_values_are_absent_and_not_errors(string json)
    {
        var body = await ReadAsync(json);

        Assert.Null(body.Text("text"));
        Assert.Null(body.Number("number"));
        Assert.Null(body.WholeNumber("whole"));
        Assert.Null(body.Boolean("yes"));
        Assert.Null(body.Identifier("id"));
        Assert.Null(body.List("items", item => item));
        Assert.False(body.HasWrongTypes);
    }

    [Fact]
    public async Task Every_wrong_typed_value_is_named_with_its_message()
    {
        var body = await ReadAsync(
            """{"text":1,"number":"1","whole":1.5,"yes":"true","id":5,"items":{},"badId":"abc"}""");

        Assert.Null(body.Text("text"));
        Assert.Null(body.Number("number"));
        Assert.Null(body.WholeNumber("whole"));
        Assert.Null(body.Boolean("yes"));
        Assert.Null(body.Identifier("id"));
        Assert.Null(body.Identifier("badId"));
        Assert.Null(body.List("items", item => item));

        var problem = Assert.Throws<ApiProblemException>(body.ThrowIfWrongTypes);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal("The request has values of the wrong kind.", problem.Title);
        AssertErrors(
            problem,
            ("text", "Enter text."),
            ("number", "Enter a number."),
            ("whole", "Enter a whole number."),
            ("yes", "Enter true or false."),
            ("id", "Enter text."),
            ("badId", "Enter text."),
            ("items", "Enter a list."));
    }

    [Theory]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("1e400")]
    [InlineData("-1e400")]
    [InlineData("1e-400")]
    [InlineData("1e30")]
    [InlineData("0.0000000000000000000000000000001")]
    public async Task A_value_that_is_not_a_storable_number_is_named(string value)
    {
        var body = await ReadAsync($$"""{"number":{{value}}}""");

        Assert.Null(body.Number("number"));
        AssertErrors(Assert.Throws<ApiProblemException>(body.ThrowIfWrongTypes), ("number", "Enter a number."));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.00")]
    [InlineData("-0")]
    [InlineData("0e-400")]
    public async Task Zero_is_a_number_however_it_is_written(string value)
    {
        var body = await ReadAsync($$"""{"number":{{value}}}""");

        Assert.Equal(0m, body.Number("number"));
        Assert.False(body.HasWrongTypes);
    }

    [Theory]
    [InlineData("\"7\"")]
    [InlineData("1.0")]
    [InlineData("1e400")]
    [InlineData("2147483648")]
    [InlineData("false")]
    public async Task A_value_that_is_not_a_whole_number_is_named(string value)
    {
        var body = await ReadAsync($$"""{"version":{{value}}}""");

        Assert.Null(body.WholeNumber("version"));
        AssertErrors(
            Assert.Throws<ApiProblemException>(body.ThrowIfWrongTypes),
            ("version", "Enter a whole number."));
    }

    [Fact]
    public async Task List_items_are_named_by_their_path()
    {
        var body = await ReadAsync(
            """{"valuations":[{"value":1},{"value":true,"id":2},5,"x",[]]}""");

        body.List("valuations", item => item is null ? null : (item.Text("id"), item.Number("value")).ToString());

        AssertErrors(
            Assert.Throws<ApiProblemException>(body.ThrowIfWrongTypes),
            ("valuations[1].id", "Enter text."),
            ("valuations[1].value", "Enter a number."),
            ("valuations[2]", "Enter an item."),
            ("valuations[3]", "Enter an item."),
            ("valuations[4]", "Enter an item."));
    }

    [Fact]
    public async Task Names_match_in_any_case_the_last_repeat_wins_and_unknown_names_are_ignored()
    {
        var body = await ReadAsync(
            """{"NAME":1,"name":"last","other":{"x":[]},"Items":[{"VALUE":"x","Value":3}]}""");

        Assert.Equal("last", body.Text("name"));
        Assert.Equal([3m], body.List("items", item => item!.Number("value"))!);
        Assert.False(body.HasWrongTypes);
    }

    public static TheoryData<byte[]> MalformedBodies() => new()
    {
        Array.Empty<byte>(),
        Utf8("{"),
        Utf8("not json"),
        Utf8("[1]"),
        Utf8("7"),
        Utf8("null"),
        Utf8("\"text\""),
        Utf8("""{"a":1,}"""),
        Utf8("""{"a":1}{}"""),
        // A property name that is not text: a lone surrogate.
        Utf8("""{"\uD800":1}"""),
    };

    [Theory]
    [MemberData(nameof(MalformedBodies))]
    public async Task A_malformed_body_is_a_generic_400(byte[] bytes)
    {
        var problem = await Assert.ThrowsAsync<ApiProblemException>(
            () => JsonBody.ReadAsync(Request(bytes), CancellationToken.None));

        AssertMalformed(problem);
        Assert.Null(await JsonBody.TryReadAsync(Request(bytes), 1024, CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Text_that_cannot_be_decoded_makes_the_body_malformed(bool badByte)
    {
        var bytes = Utf8($$"""{"items":[{"text":"{{(badByte ? "?" : "\\uD800")}}"}]}""");
        if (badByte)
        {
            bytes[Array.IndexOf(bytes, (byte)'?')] = 0xFF;
        }

        var body = await JsonBody.ReadAsync(Request(bytes), CancellationToken.None);

        AssertMalformed(Assert.Throws<ApiProblemException>(
            () => body.List("items", item => item!.Text("text"))));
    }

    [Fact]
    public async Task A_nested_property_name_that_is_not_text_makes_the_body_malformed()
    {
        var body = await ReadAsync("""{"items":[{"\uD800":1}]}""");

        AssertMalformed(Assert.Throws<ApiProblemException>(() => body.List("items", item => item)));
    }

    [Fact]
    public async Task A_byte_order_mark_is_accepted_by_the_required_read()
    {
        byte[] bytes = [0xEF, 0xBB, 0xBF, .. Utf8("""{"text":"a"}""")];

        var body = await JsonBody.ReadAsync(Request(bytes), CancellationToken.None);

        Assert.Equal("a", body.Text("text"));
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData(null)]
    public async Task Another_content_type_is_not_read(string? contentType)
    {
        var bytes = Utf8("{}");

        var problem = await Assert.ThrowsAsync<ApiProblemException>(
            () => JsonBody.ReadAsync(Request(bytes, contentType), CancellationToken.None));

        Assert.Equal(StatusCodes.Status415UnsupportedMediaType, problem.StatusCode);
        Assert.Null(problem.Errors);
        Assert.Null(await JsonBody.TryReadAsync(Request(bytes, contentType), 1024, CancellationToken.None));
    }

    [Fact]
    public async Task No_more_than_the_limit_is_read()
    {
        const string json = """{"text":"a"}""";
        var exact = Utf8(json.PadRight(64));
        var over = new MemoryStream(Utf8(json.PadRight(500)));
        var request = Request([]);
        request.Body = over;

        Assert.NotNull(await JsonBody.TryReadAsync(Request(exact), 64, CancellationToken.None));
        Assert.Null(await JsonBody.TryReadAsync(request, 64, CancellationToken.None));
        Assert.Equal(65, over.Position);
    }

    // A body cut off in transit is the caller's failure, as it was when bound, not a server error.
    [Theory]
    [InlineData(null, StatusCodes.Status400BadRequest)]
    [InlineData(StatusCodes.Status408RequestTimeout, StatusCodes.Status408RequestTimeout)]
    public async Task A_body_that_cannot_be_received_keeps_a_client_error_status(
        int? requestStatus,
        int expected)
    {
        var request = Request([]);
        request.Body = new FailingStream(requestStatus is { } status
            ? new BadHttpRequestException("Unexpected end of request content.", status)
            : new IOException("The connection was reset."));

        var problem = await Assert.ThrowsAsync<ApiProblemException>(
            () => JsonBody.ReadAsync(request, CancellationToken.None));

        Assert.Equal(expected, problem.StatusCode);
        Assert.Equal("The request body is invalid.", problem.Title);
        Assert.Null(problem.Errors);
    }

    private sealed class FailingStream(Exception failure) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromException<int>(failure);
    }

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static HttpRequest Request(byte[] body, string? contentType = "application/json")
    {
        var context = new DefaultHttpContext();
        context.Request.ContentType = contentType;
        context.Request.Body = new MemoryStream(body);
        return context.Request;
    }

    private static Task<JsonBody> ReadAsync(string json) =>
        JsonBody.ReadAsync(Request(Utf8(json)), CancellationToken.None);

    private static void AssertMalformed(ApiProblemException problem)
    {
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal("The request body is invalid.", problem.Title);
        Assert.Null(problem.Errors);
    }

    private static void AssertErrors(
        ApiProblemException problem,
        params (string Key, string Message)[] expected) =>
        Assert.Equal(
            expected.Select(error => $"{error.Key}: {error.Message}").Order(StringComparer.Ordinal),
            problem.Errors!
                .Select(error => $"{error.Key}: {string.Join('|', error.Value)}")
                .Order(StringComparer.Ordinal));
}
