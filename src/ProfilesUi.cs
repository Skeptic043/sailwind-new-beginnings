using System;
using System.Collections.Generic;
using UnityEngine;

namespace NewBeginnings
{
    // Saves the current setup under a name, or loads or deletes a saved one.
    // Laid out like the exclusion editor, on the larger parchment.
    internal sealed class ProfilesUi : MonoBehaviour
    {
        private const int RowsPerPage = 4;
        private MenuUi owner;
        private TextMesh message;
        private MenuUiButton nameField;
        private MenuUiButton load;
        private MenuUiButton save;
        private MenuUiButton delete;
        private MenuUiButton previous;
        private MenuUiButton next;
        private readonly MenuUiButton[] rows = new MenuUiButton[RowsPerPage];
        private List<SetupProfile> profiles = new List<SetupProfile>();
        private SetupProfile selected;
        private string profileName = "";
        private bool typing;
        private bool selectAll;
        private int page;
        // Overwriting and deleting take a second click on the same button.
        private bool confirmingSave;
        private bool confirmingDelete;
        private bool wasConfirmingSave;
        private bool wasConfirmingDelete;
        internal bool IsOpen { get; private set; }

        internal static ProfilesUi Create(MenuUi owner, Transform parent)
        {
            var root = new GameObject("New Beginnings Profiles");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, MenuUi.StartingOptionsOffsetY, 0f);
            var ui = root.AddComponent<ProfilesUi>();
            ui.owner = owner;
            ui.Build();
            owner.AddScroll(root.transform, "Profiles scroll", MenuScroll.Variant.MissionSheet,
                .02f, 4.75f, 2.65f);
            MenuSlide.AttachHorizontal(root);
            return ui;
        }

        private MenuUiButton Button(string name, string label, float x, float y, float width, float height, Action action)
        {
            var button = owner.MakeButton(transform, name, x, y, width, height, () =>
            {
                wasConfirmingSave = confirmingSave;
                wasConfirmingDelete = confirmingDelete;
                confirmingSave = confirmingDelete = false;
                typing = false;
                action();
                Refresh();
            });
            MenuUi.SetButtonText(button, label);
            return button;
        }

        private void Build()
        {
            owner.MakeLabel(transform, "Profiles title", "Profiles", 0f, .78f, .016f);
            nameField = Button("Profile name", "", 0f, .54f, 2.60f, .48f, () =>
            {
                typing = true;
                selectAll = profileName.Length > 0;
            });
            nameField.description = "Type a name, then press Save to keep your current setup under it.";
            message = owner.MakeLabel(transform, "Profiles message", "", 0f, .35f, .010f);
            for (var i = 0; i < rows.Length; ++i)
            {
                var row = i;
                rows[i] = Button("Profile row " + (i + 1), "", 0f, .18f - .16f * i, 3.25f, .43f, () => Select(row));
                rows[i].description = "Select this profile to load or delete it.";
            }
            previous = Button("Previous profiles page", "<", -1.45f, -.51f, .40f, .45f, () => page--);
            load = Button("Load profile", "Load", -.80f, -.51f, .75f, .45f, Load);
            save = Button("Save profile", "Save", 0f, -.51f, .75f, .45f, Save);
            delete = Button("Delete profile", "Delete", .80f, -.51f, .75f, .45f, Delete);
            next = Button("Next profiles page", ">", 1.45f, -.51f, .40f, .45f, () => page++);
            var done = Button("Close profiles", "Done", 0f, -.76f, .82f, .64f, Close);
            done.description = "Return to the new-game menu.";
        }

        internal void Open()
        {
            if (IsOpen || Plugin.Instance == null) return;
            IsOpen = true;
            typing = confirmingSave = confirmingDelete = false;
            message.text = Plugin.Instance.ActiveScenario == null ? ""
                : "Loading changes your shared setup and reapplies the scenario presets.";
            owner.ShowStartingOptions(true);
            gameObject.SetActive(true);
            ReadProfiles();
            if (selected != null)
            {
                profileName = selected.Name;
                page = Math.Max(0, profiles.FindIndex(profile => profile.Path == selected.Path)) / RowsPerPage;
            }
            Show();
        }

        internal void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            typing = confirmingSave = confirmingDelete = false;
            gameObject.SetActive(false);
            owner.ShowStartingOptions(false);
        }

        // Escape (MenuUi.StepBack): stop typing, then drop a pending overwrite or
        // delete, then leave as Done does.
        internal void StepBack()
        {
            if (typing) typing = false;
            else if (confirmingSave || confirmingDelete) { confirmingSave = confirmingDelete = false; message.text = ""; }
            else { Close(); return; }
            Refresh();
        }

        private void OnDisable()
        {
            if (IsOpen) Close();
        }

        private void Select(int row)
        {
            var index = page * RowsPerPage + row;
            if (index >= profiles.Count) return;
            selected = profiles[index];
            profileName = selected.Name;
            message.text = "";
        }

        private void Load()
        {
            var plugin = Plugin.Instance;
            if (plugin == null || selected == null) return;
            try
            {
                plugin.LoadSetupProfile(selected);
                message.text = "Loaded " + selected.Name + ".";
            }
            catch (Exception exception)
            {
                message.text = "This profile could not be loaded.";
                plugin.Error("The " + selected.Name + " profile could not be loaded.", exception);
            }
        }

        private void Save()
        {
            var plugin = Plugin.Instance;
            var name = SetupProfiles.CleanName(profileName);
            if (plugin == null || name.Length == 0 || !plugin.CanSaveSetupProfile) return;
            try
            {
                var existing = plugin.FindSetupProfile(name);
                if (existing != null && !wasConfirmingSave)
                {
                    confirmingSave = true;
                    message.text = "Press Overwrite to replace " + existing.Name + ".";
                    return;
                }
                selected = plugin.SaveSetupProfile(name);
                profileName = selected.Name;
                message.text = "Saved " + selected.Name + ".";
            }
            catch (Exception exception)
            {
                message.text = "This profile could not be saved.";
                plugin.Error("The " + name + " profile could not be saved.", exception);
            }
        }

        private void Delete()
        {
            var plugin = Plugin.Instance;
            if (plugin == null || selected == null) return;
            if (!wasConfirmingDelete)
            {
                confirmingDelete = true;
                message.text = "Press Delete again to delete " + selected.Name + ".";
                return;
            }
            try
            {
                plugin.DeleteSetupProfile(selected);
                message.text = "Deleted " + selected.Name + ".";
                selected = null;
            }
            catch (Exception exception)
            {
                message.text = "This profile could not be deleted.";
                plugin.Error("The " + selected.Name + " profile could not be deleted.", exception);
            }
        }

        // Rereads the saved profiles, so files added or removed by hand show up.
        internal void Refresh()
        {
            if (!IsOpen || Plugin.Instance == null) return;
            ReadProfiles();
            Show();
        }

        private void ReadProfiles()
        {
            var plugin = Plugin.Instance;
            try { profiles = plugin.ListSetupProfiles(); }
            catch (Exception exception)
            {
                profiles = new List<SetupProfile>();
                message.text = "Saved profiles could not be read.";
                plugin.Warn("New Beginnings could not read its saved profiles: " + exception.Message);
            }
            if (selected != null) selected = profiles.Find(profile => profile.Path == selected.Path);
        }

        private void Show()
        {
            var plugin = Plugin.Instance;
            if (!IsOpen || plugin == null) return;
            var pages = Math.Max(1, (profiles.Count + RowsPerPage - 1) / RowsPerPage);
            page = Math.Max(0, Math.Min(page, pages - 1));
            if (profiles.Count == 0 && message.text.Length == 0)
                message.text = "No saved profiles yet. Type a name and press Save.";
            for (var i = 0; i < rows.Length; ++i)
            {
                var index = page * RowsPerPage + i;
                var visible = index < profiles.Count;
                rows[i].transform.parent.gameObject.SetActive(visible);
                if (!visible) continue;
                var profile = profiles[index];
                MenuUi.SetButtonText(rows[i], selected != null && profile.Path == selected.Path
                    ? "> " + profile.Name + " <" : profile.Name);
            }
            MenuUi.SetEnabled(previous, page > 0);
            MenuUi.SetEnabled(next, page < pages - 1);
            MenuUi.SetEnabled(load, selected != null);
            MenuUi.SetEnabled(delete, selected != null);
            MenuUi.SetButtonText(delete, confirmingDelete ? "Confirm delete" : "Delete");
            var canSave = plugin.CanSaveSetupProfile;
            MenuUi.SetEnabled(save, canSave && SetupProfiles.CleanName(profileName).Length > 0);
            MenuUi.SetButtonText(save, confirmingSave ? "Overwrite" : "Save");
            save.description = canSave ? "Keep your current setup under this name."
                : "Profiles are saved from your own setup. Leave the scenario to save one.";
            load.description = "Replace your shared setup. Scenario presets still apply.";
            RefreshName();
        }

        private void RefreshName()
        {
            MenuUi.SetButtonText(nameField, typing
                ? "Name: " + (selectAll ? "[" + profileName + "]" : profileName) + "|"
                : profileName.Length == 0 ? "Profile name..." : "Name: " + profileName);
            MenuUi.ButtonText(nameField).color = !typing && profileName.Length == 0
                ? new Color(.30f, .23f, .19f, 1f) : new Color(.06f, .035f, .02f, 1f);
        }

        private void Update()
        {
            if (!IsOpen) return;
            var scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > .01f)
            {
                page += scroll < 0f ? 1 : -1;
                Show();
            }
            if (!typing) return;
            // MenuUi.StepBack owns Escape; no typing this frame.
            if (Input.GetKeyDown(KeyCode.Escape)) return;
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.A))
            {
                selectAll = true;
                RefreshName();
            }
            var value = profileName;
            var changed = false;
            foreach (var character in Input.inputString)
            {
                if (character == '\n' || character == '\r')
                {
                    typing = false;
                    profileName = value;
                    Show();
                    return;
                }
                if (character == '\b')
                {
                    value = selectAll || value.Length == 0 ? "" : value.Substring(0, value.Length - 1);
                    selectAll = false;
                    changed = true;
                }
                else if (!char.IsControl(character) && (selectAll ? 0 : value.Length) < SetupProfiles.MaximumNameLength)
                {
                    value = (selectAll ? "" : value) + character;
                    selectAll = false;
                    changed = true;
                }
            }
            if (Input.GetKeyDown(KeyCode.Delete))
            {
                value = "";
                selectAll = false;
                changed = true;
            }
            if (!changed) return;
            profileName = value;
            confirmingSave = false;
            Show();
        }
    }
}
