// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>CE §7, a function: its role, what draws it, who else uses that drawing, and its actions (D-86).</summary>
public sealed class FunctionSection : PartEditorSection
{
    public const string SectionId = "function";

    private readonly PartEditSession _session;
    private readonly ISymbolLookup? _lookup;
    private readonly bool _symbolMode;
    private readonly List<RelayCommand> _commands = [];
    private ComponentFunction? _function;
    private string _title = string.Empty;

    public FunctionSection(PartEditorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _session = context.Session;
        _lookup = context.Lookup;
        _symbolMode = context.IsSymbolMode;
        Role = new EditorField("role", LibraryStrings.FieldRole, FieldKind.Text, _ => _function?.Role ?? string.Empty, RenameTo, Apply);
        Fields =
        [
            Role,
            new("drawnBy", LibraryStrings.FieldDrawnBy, FieldKind.ReadOnly, _ => _function?.SymbolId.Value ?? string.Empty, null, Apply),
            new("drawing", LibraryStrings.FieldDrawing, FieldKind.ReadOnly, _ => SourceText(_function), null, Apply),
            new("usedBy", LibraryStrings.FieldUsedBy, FieldKind.ReadOnly,
                _ => _function is { UsedBy.Count: > 0 } f ? LibraryStrings.Format(LibraryStrings.UsedByParts, f.UsedBy.Count) : "–", null, Apply),
        ];
        Actions =
        [
            Action(LibraryStrings.ActionCopyForPart, CopyForPart, () => _function is { CanDraw: false, Symbol: not null }),
            Action(LibraryStrings.ActionEditTheSymbol, () => Apply(FunctionEdits.EditShared(_function!)), () => _function is { Source: DrawingSource.Shared }),
            Action(LibraryStrings.ActionAutoMap, AutoMap, () => _function?.Symbol is not null),
            Action(LibraryStrings.ActionGenerateBox, () => Apply(BoxDrawing.Generate(_function!.Role, _function.Symbol!)), () => _function is { CanDraw: true, Symbol: not null }),
            Action(LibraryStrings.ActionRemoveFunction, Remove, () => _function is not null),
        ];
    }

    public override string Id => SectionId;

    public override string Title => _title;

    public EditorField Role { get; }

    public IReadOnlyList<EditorField> Fields { get; }

    public IReadOnlyList<SectionAction> Actions { get; }

    public override bool AppliesTo(EditorSelection selection) => !_symbolMode && selection?.Kind == SelectionKind.Function;

    public override void ShowSelection(EditorSelection selection, IReadOnlyList<ComponentFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        _function = selection?.Role is { } role ? functions.FirstOrDefault(f => f.Role == role) : null;
        _title = LibraryStrings.Format(LibraryStrings.SectionFunction, _function?.Role ?? string.Empty);
        OnPropertyChanged(nameof(Title));
    }

    public override void Refresh(Part part, bool editable)
    {
        foreach (var field in Fields)
        {
            field.Refresh(part, editable);
        }

        foreach (var command in _commands)
        {
            command.NotifyCanExecuteChanged();
        }
    }

    public override bool Shows(string field) => field == "symbols";

    /// <summary>Role names (PE-07): lower-case letters, digits and '-'.</summary>
    public static bool IsRoleName(string role) =>
        !string.IsNullOrEmpty(role) && role.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    internal static string SourceText(ComponentFunction? function) => function?.Source switch
    {
        DrawingSource.Own => LibraryStrings.SourceOwn,
        DrawingSource.Shared => LibraryStrings.SourceShared,
        DrawingSource.ReadOnly => LibraryStrings.SourceReadOnly,
        DrawingSource.Missing => LibraryStrings.SourceMissing,
        _ => string.Empty,
    };

    private void Apply(IPartEdit edit) => _session.Apply(edit);

    private SectionAction Action(string label, Action run, Func<bool> can)
    {
        var command = new RelayCommand(run, () => !_session.IsReadOnly && can());
        _commands.Add(command);
        return new SectionAction(label, command);
    }

    private IPartEdit? RenameTo(string value) =>
        _function is { } f && IsRoleName(value.Trim()) && value.Trim() != f.Role ? FunctionEdits.Rename(f.Role, value.Trim()) : null;

    private void CopyForPart()
    {
        if (_function is { } f)
        {
            var id = _lookup is null ? FunctionEdits.OwnSymbolId(_session.Draft, f.Role) : FunctionEdits.FreeSymbolId(_session.State, f.Role, _lookup);
            Apply(FunctionEdits.CopyForThisPart(f, id));
        }
    }

    private void AutoMap()
    {
        if (_function is { Symbol: { } symbol } f)
        {
            Apply(FunctionEdits.AutoMap(f.Role, symbol));
        }
    }

    private void Remove()
    {
        if (_function is { } f)
        {
            Apply(FunctionEdits.Remove(f.Role));
        }
    }
}
