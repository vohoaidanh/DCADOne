// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Dcad.App.ViewModels;

/// <summary>One answer of a one-letter question: the letter and the word its prompt gives it ("[S]plice" → S, Splice).</summary>
public sealed record CommandChoice(char Key, string Label, IRelayCommand Choose);

/// <summary>
/// CR-20: a running command's question asked in a dialog while the command input is off (<see cref="Settings.AppSettings.CommandLine"/>)
/// - the prompt as the command words it, and either a text to type (an empty answer is the command's default) or one button per
/// one-letter answer. <see cref="Answer"/> is what the command line gets; null = cancelled.
/// </summary>
public sealed partial class CommandQuestionViewModel : ObservableObject
{
    [ObservableProperty]
    private string _text = string.Empty;

    /// <param name="command">The command asking (the dialog's title).</param>
    /// <param name="prompt">Its prompt.</param>
    /// <param name="choiceKeys">The one-letter answers ("SAC"), or null for a typed answer.</param>
    public CommandQuestionViewModel(string? command, string prompt, string? choiceKeys)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        Title = command ?? string.Empty;
        Prompt = prompt;
        Choices = [.. (choiceKeys ?? string.Empty).Select(key => new CommandChoice(key, LabelOf(prompt, key), new RelayCommand(() => Finish(key.ToString()))))];
    }

    public string Title { get; }

    public string Prompt { get; }

    public IReadOnlyList<CommandChoice> Choices { get; }

    public bool HasChoices => Choices.Count > 0;

    public bool TakesText => !HasChoices;

    /// <summary>What the command gets; null while open or when cancelled.</summary>
    public string? Answer { get; private set; }

    /// <summary>Raised once answered or cancelled; the dialog closes on it.</summary>
    public event EventHandler? Closed;

    [RelayCommand]
    private void Accept() => Finish(Text.Trim());

    [RelayCommand]
    private void Cancel()
    {
        Answer = null;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A letter pressed in the dialog: the answer it is, when it is one.</summary>
    public bool ChooseKey(char letter)
    {
        var choice = Choices.FirstOrDefault(c => char.ToUpperInvariant(c.Key) == char.ToUpperInvariant(letter));
        if (choice is null)
        {
            return false;
        }

        choice.Choose.Execute(null);
        return true;
    }

    private void Finish(string answer)
    {
        Answer = answer;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The word the prompt marks for <paramref name="key"/>: "[S]plice" → "Splice", "[Y]es" → "Yes"; the letter alone
    /// when the prompt does not mark it.</summary>
    internal static string LabelOf(string prompt, char key)
    {
        var at = prompt.IndexOf($"[{key}]", StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return key.ToString();
        }

        var end = at + 3;
        while (end < prompt.Length && char.IsLetter(prompt[end]))
        {
            end++;
        }

        return prompt[at + 1] + prompt[(at + 3)..end];
    }
}
