// SPDX-License-Identifier: MIT

using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.MenuBar.Widgets;
using Content.Shared.Input;
using Content.Shared.Moonlight.Language;
using Robust.Client.UserInterface;
using Robust.Shared.Input.Binding;
using Robust.Shared.IoC;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client.Moonlight.Language;

public sealed partial class LanguageMenuController : ILanguageMenuController
{
    [Dependency] private IUserInterfaceManager _uiManager = default!;

    private LanguageMenuWindow? _window;
    private MenuButton? _button;

    public void LoadButton()
    {
        var menuBar = _uiManager.GetActiveUIWidgetOrNull<GameTopMenuBar>();
        _button = menuBar?.LanguageButton;

        if (_button != null)
            _button.OnPressed += OnButtonPressed;

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.OpenLanguageMenu, InputCmdHandler.FromDelegate(_ => Toggle()))
            .Register<LanguageMenuController>();
    }

    public void UnloadButton()
    {
        if (_button != null)
            _button.OnPressed -= OnButtonPressed;

        _button = null;

        CommandBinds.Unregister<LanguageMenuController>();

        if (_window == null)
            return;

        _window.OnOpen -= OnWindowOpen;
        _window.OnClose -= OnWindowClosed;
        _window.Close();
        _window.Dispose();
        _window = null;
    }

    public void Toggle()
    {
        if (_window is { Disposed: false })
        {
            if (_window.IsOpen)
            {
                _window.Close();
                return;
            }

            _window.OpenCentered();
            return;
        }

        _window = _uiManager.CreateWindow<LanguageMenuWindow>();
        _window.OnOpen += OnWindowOpen;
        _window.OnClose += OnWindowClosed;
        _window.OpenCentered();
    }

    private void OnButtonPressed(ButtonEventArgs args)
    {
        Toggle();
    }

    private void OnWindowOpen()
    {
        _button?.SetClickPressed(true);
    }

    private void OnWindowClosed()
    {
        _button?.SetClickPressed(false);
    }
}
