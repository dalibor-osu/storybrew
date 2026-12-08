using BrewLib.UserInterface;
using BrewLib.Util;
using OpenTK;
using StorybrewEditor.ScreenLayers;
using StorybrewEditor.Storyboarding;
using System;
using System.Diagnostics;

namespace StorybrewEditor.UserInterface.Components
{
    public class SettingsMenu : Widget
    {
        private readonly LinearLayout layout;
        private Project project;

        public override Vector2 MinSize => layout.MinSize;
        public override Vector2 MaxSize => layout.MaxSize;
        public override Vector2 PreferredSize => layout.PreferredSize;

        public SettingsMenu(WidgetManager manager, Project project) : base(manager)
        {
            this.project = project;

            Button referencedAssemblyButton, floatingPointTimeButton, helpButton;
            PathSelector textEditorSelector;
            Textbox textEditorArgumentsTextbox;
            Label dimLabel;
            Slider dimSlider;

            Add(layout = new LinearLayout(manager)
            {
                StyleName = "panel",
                Padding = new FourSide(16),
                FitChildren = true,
                Fill = true,
                Children = new Widget[]
                    {
                    new Label(manager)
                    {
                        Text = "Settings",
                        CanGrow = false,
                    },
                    new LinearLayout(manager)
                    {
                        Fill = true,
                        FitChildren = true,
                        CanGrow = false,
                        Children = new Widget[]
                        {
                            helpButton = new Button(manager)
                            {
                                Text = "Help!",
                                AnchorFrom = BoxAlignment.Centre,
                                AnchorTo = BoxAlignment.Centre,
                            },
                            referencedAssemblyButton = new Button(manager)
                            {
                                Text = "Referenced Assemblies",
                                AnchorFrom = BoxAlignment.Centre,
                                AnchorTo = BoxAlignment.Centre,
                            },
                            new LinearLayout(manager)
                            {
                                StyleName = "condensed",
                                FitChildren = true,
                                Children = new Widget[]
                                {
                                    dimLabel = new Label(manager)
                                    {
                                        StyleName = "small",
                                        Text = "Dim",
                                    },
                                    dimSlider = new Slider(manager)
                                    {
                                        StyleName = "small",
                                        AnchorFrom = BoxAlignment.Centre,
                                        AnchorTo = BoxAlignment.Centre,
                                        Value = 0,
                                        Step = .05f,
                                    },
                                }
                            },
                            floatingPointTimeButton = new Button(manager)
                            {
                                Text = "Export Time as Floating Point",
                                AnchorFrom = BoxAlignment.Centre,
                                AnchorTo = BoxAlignment.Centre,
                                Checkable = true,
                                Checked = project.ExportSettings.UseFloatForTime,
                                Tooltip = "A storyboard exported with this option enabled\nwill only be compatible with lazer",
                            },
                            new LinearLayout(manager)
                            {
                                StyleName = "condensed",
                                FitChildren = true,
                                Children = new Widget[]
                                {
                                    textEditorSelector = new PathSelector(manager, PathSelectorMode.OpenFile)
                                    {
                                        LabelText = "Text editor (empty: VS Code)",
                                        Filter = OperatingSystem.IsWindows() ? "Programs (*.exe;*.cmd;*.bat)|*.exe;*.cmd;*.bat|All files (*.*)|*.*" : "All files|*",
                                        Tooltip = "Program used to open scripts:\na path, or a command such as kate, gedit or notepad++.\nLeave empty to use Visual Studio Code.",
                                    },
                                    textEditorArgumentsTextbox = new Textbox(manager)
                                    {
                                        LabelText = "Text editor arguments",
                                        Tooltip = "{file} is replaced by the script's path,\n{folder} by the project folder.",
                                    },
                                }
                            },
                        }
                    }
                },
            });

            helpButton.OnClick += (sender, e) => Process.Start(new ProcessStartInfo() 
            { 
                FileName = $"https://github.com/{Program.Repository}/wiki",
                UseShellExecute = true
            });
            referencedAssemblyButton.OnClick += (sender, e) => Manager.ScreenLayerManager.Add(new ReferencedAssemblyConfig(project));
            dimSlider.OnValueChanged += (sender, e) =>
            {
                project.DimFactor = dimSlider.Value;
                dimLabel.Text = $"Dim ({project.DimFactor:p})";
            };
            floatingPointTimeButton.OnValueChanged += (sender, e) => project.ExportSettings.UseFloatForTime = floatingPointTimeButton.Checked;

            textEditorSelector.Value = Program.Settings.TextEditor;
            textEditorSelector.OnValueCommited += (sender, e) =>
            {
                Program.Settings.TextEditor.Set((textEditorSelector.Value ?? string.Empty).Trim());
                Program.Settings.Save();
            };
            textEditorArgumentsTextbox.Value = Program.Settings.TextEditorArguments;
            textEditorArgumentsTextbox.OnValueCommited += (sender, e) =>
            {
                var arguments = (textEditorArgumentsTextbox.Value ?? string.Empty).Trim();
                if (arguments.Length == 0)
                    textEditorArgumentsTextbox.Value = arguments = Settings.DefaultTextEditorArguments;
                Program.Settings.TextEditorArguments.Set(arguments);
                Program.Settings.Save();
            };
        }

        protected override void Dispose(bool disposing)
        {
            project = null;
            base.Dispose(disposing);
        }

        protected override void Layout()
        {
            base.Layout();
            layout.Size = Size;
        }
    }
}
