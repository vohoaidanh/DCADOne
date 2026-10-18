// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;

namespace Dcad.Core.Variants;

/// <summary>
/// A boolean expression over option codes deciding whether an entity exists in a configuration.
/// Grammar: <c>expr := term ('|' term)*; term := factor ('&amp;' factor)*; factor := '!' factor | '(' expr ')' | CODE</c>.
/// CODE is <c>[A-Za-z0-9_]+</c>. An empty expression means "always present".
/// </summary>
public sealed class VariantExpression
{
    private readonly Node _root;

    private VariantExpression(string text, Node root, IReadOnlySet<string> codes)
    {
        Text = text;
        _root = root;
        ReferencedCodes = codes;
    }

    public string Text { get; }

    public IReadOnlySet<string> ReferencedCodes { get; }

    public static VariantExpression Parse(string text) =>
        TryParse(text, out var expression, out var error)
            ? expression
            : throw new FormatException($"Invalid variant expression at position {error!.Position}: {error.Message}");

    public static bool TryParse(string? text, [NotNullWhen(true)] out VariantExpression? expression, out VariantParseError? error)
    {
        expression = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = new VariantParseError(0, "Expression is empty.");
            return false;
        }

        var parser = new Parser(text);
        try
        {
            var root = parser.ParseExpression();
            parser.ExpectEnd();
            expression = new VariantExpression(text.Trim(), root, parser.Codes);
            return true;
        }
        catch (ParseFailure failure)
        {
            error = failure.Error;
            return false;
        }
    }

    /// <summary>True when <paramref name="expression"/> is null/blank or evaluates to true.</summary>
    public static bool IsPresent(string? expression, IReadOnlySet<string> enabledOptions) =>
        string.IsNullOrWhiteSpace(expression) || Parse(expression).Evaluate(enabledOptions);

    public bool Evaluate(IReadOnlySet<string> enabledOptions)
    {
        ArgumentNullException.ThrowIfNull(enabledOptions);
        return _root.Evaluate(enabledOptions);
    }

    public override string ToString() => Text;

    private abstract record Node
    {
        public abstract bool Evaluate(IReadOnlySet<string> options);
    }

    private sealed record CodeNode(string Code) : Node
    {
        public override bool Evaluate(IReadOnlySet<string> options) => options.Contains(Code);
    }

    private sealed record NotNode(Node Operand) : Node
    {
        public override bool Evaluate(IReadOnlySet<string> options) => !Operand.Evaluate(options);
    }

    private sealed record AndNode(Node Left, Node Right) : Node
    {
        public override bool Evaluate(IReadOnlySet<string> options) => Left.Evaluate(options) && Right.Evaluate(options);
    }

    private sealed record OrNode(Node Left, Node Right) : Node
    {
        public override bool Evaluate(IReadOnlySet<string> options) => Left.Evaluate(options) || Right.Evaluate(options);
    }

    private sealed class ParseFailure(VariantParseError error) : Exception(error.Message)
    {
        public VariantParseError Error { get; } = error;
    }

    private sealed class Parser(string text)
    {
        private int _pos;

        public HashSet<string> Codes { get; } = new(StringComparer.Ordinal);

        public Node ParseExpression()
        {
            var left = ParseTerm();
            while (Peek() == '|')
            {
                _pos++;
                left = new OrNode(left, ParseTerm());
            }

            return left;
        }

        public void ExpectEnd()
        {
            SkipWhitespace();
            if (_pos < text.Length)
            {
                throw Fail($"Unexpected '{text[_pos]}'.");
            }
        }

        private Node ParseTerm()
        {
            var left = ParseFactor();
            while (Peek() == '&')
            {
                _pos++;
                left = new AndNode(left, ParseFactor());
            }

            return left;
        }

        private Node ParseFactor()
        {
            var c = Peek();
            if (c == '!')
            {
                _pos++;
                return new NotNode(ParseFactor());
            }

            if (c == '(')
            {
                _pos++;
                var inner = ParseExpression();
                if (Peek() != ')')
                {
                    throw Fail("Missing ')'.");
                }

                _pos++;
                return inner;
            }

            var start = _pos;
            while (_pos < text.Length && IsCodeChar(text[_pos]))
            {
                _pos++;
            }

            if (_pos == start)
            {
                throw Fail(_pos < text.Length ? $"Expected an option code, found '{text[_pos]}'." : "Expected an option code.");
            }

            var code = text[start.._pos];
            Codes.Add(code);
            return new CodeNode(code);
        }

        private char? Peek()
        {
            SkipWhitespace();
            return _pos < text.Length ? text[_pos] : null;
        }

        private void SkipWhitespace()
        {
            while (_pos < text.Length && char.IsWhiteSpace(text[_pos]))
            {
                _pos++;
            }
        }

        private ParseFailure Fail(string message) => new(new VariantParseError(_pos, message));
    }

    internal static bool IsCodeChar(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>True when <paramref name="code"/> is a valid option code.</summary>
    public static bool IsValidCode(string? code) => !string.IsNullOrEmpty(code) && code.All(IsCodeChar);
}
