// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;

namespace Dcad.IO.Project;

/// <summary>A project or library file is invalid; <see cref="File"/>, <see cref="JsonPath"/> and <see cref="LineNumber"/> say where.</summary>
public class ProjectFormatException : Exception
{
    public ProjectFormatException()
    {
    }

    public ProjectFormatException(string message)
        : base(message)
    {
    }

    public ProjectFormatException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public ProjectFormatException(string file, string message, Exception? innerException)
        : base($"{file}: {message}", innerException)
    {
        File = file;
    }

    /// <summary>Path of the file relative to the project or library folder.</summary>
    public string? File { get; }

    /// <summary>JSON path of the offending value (<c>$.devices[2].tag</c>), when known.</summary>
    public string? JsonPath { get; init; }

    /// <summary>One-based line number, when known.</summary>
    public long? LineNumber { get; init; }

    internal static ProjectFormatException FromJson(string file, JsonException exception) =>
        new(file, exception.Message, exception)
        {
            JsonPath = exception.Path,
            LineNumber = exception.LineNumber + 1,
        };
}
