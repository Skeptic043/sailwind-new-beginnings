using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    // Roster creator and editor for optional Virtual Crew starting crew.
    // Opens over StartingOptionsUi's parchment and edits its live draft list.
    internal sealed class VirtualCrewUi : MonoBehaviour
    {
        private const int RowsPerPage = 5;
        private static readonly FieldInfo UiCameraField = AccessTools.Field(typeof(MouseButtonPointer), "uiCam");
        private static readonly System.Random StatRng = new System.Random();

        private MenuUi owner;
        private Action onClose;
        private List<StartingCrewMember> roster;

        private GameObject listRoot;
        private GameObject editorRoot;

        // Roster list controls
        private TextMesh listMessage;
        private readonly MenuUiButton[] rows = new MenuUiButton[RowsPerPage];
        private MenuUiButton previousButton;
        private MenuUiButton nextButton;
        private MenuUiButton editButton;
        private MenuUiButton duplicateButton;
        private MenuUiButton deleteButton;
        private int selectedIndex = -1;
        private int page;

        // Crew editor controls
        private TextMesh editorTitle;
        private TextMesh editorMessage;
        private MenuUiButton nameButton;
        private MenuUiButton roleButton;
        private MenuUiButton saveButton;
        private readonly TextMesh[] statLabels = new TextMesh[2];
        private readonly TextMesh[] statValues = new TextMesh[2];
        private readonly MenuUiButton[] statMinus = new MenuUiButton[2];
        private readonly MenuUiButton[] statPlus = new MenuUiButton[2];
        private readonly BoxCollider[] statHitBoxes = new BoxCollider[2];
        private StartingCrewMember editingMember;
        private int editingIndex = -1;
        private bool editing;
        private bool typingName;
        private bool selectAll;

        internal bool IsOpen { get; private set; }

        internal static VirtualCrewUi Create(MenuUi owner, Transform parent, Action onClose)
        {
            var root = new GameObject("New Beginnings Virtual Crew");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            var ui = root.AddComponent<VirtualCrewUi>();
            ui.owner = owner;
            ui.onClose = onClose;
            ui.Build();
            owner.AddScroll(root.transform, "Virtual Crew scroll", MenuScroll.Variant.MissionSheet,
                0f, 4.75f, 2.85f);
            MenuSlide.AttachHorizontal(root);
            return ui;
        }

        private MenuUiButton Button(Transform parent, string name, string label,
            float x, float y, float width, float height, Action action)
        {
            var button = owner.MakeButton(parent, name, x, y, width, height, () =>
            {
                // MouseButtonPointer also activates the hovered button on PickUp
                // after Update has already consumed that key as text.
                if (typingName && !Input.GetMouseButtonDown(0)) return;
                typingName = false;
                action();
                Refresh();
            });
            MenuUi.SetButtonText(button, label);
            return button;
        }

        private void Build()
        {
            BuildListView();
            BuildEditorView();
        }

        private void BuildListView()
        {
            listRoot = new GameObject("Virtual Crew List");
            listRoot.transform.SetParent(transform, false);
            MenuSlide.AttachDepth(listRoot, owner.FrontSign);
            var root = listRoot.transform;

            owner.MakeLabel(root, "Virtual Crew title", "Virtual Crew", 0f, .88f, .016f);
            listMessage = owner.MakeLabel(root, "Virtual Crew message", "", 0f, .68f, .0095f);

            for (var i = 0; i < rows.Length; i++)
            {
                var row = i;
                rows[i] = Button(root, "Crew row " + (i + 1), "", 0f, .48f - .19f * i, 3.30f, .42f, () => SelectRow(row));
                rows[i].description = "Select this crew member to edit, duplicate or delete them.";
            }

            previousButton = Button(root, "Previous crew page", "<", -1.52f, -.56f, .36f, .44f, () => ChangePage(-1));
            var add = Button(root, "Add crew", "Add", -.98f, -.56f, .62f, .44f, BeginAdd);
            add.description = "Create a new starting crew member.";
            editButton = Button(root, "Edit crew", "Edit", -.32f, -.56f, .62f, .44f, BeginEdit);
            editButton.description = "Edit the selected crew member's name, role and stats.";
            duplicateButton = Button(root, "Duplicate crew", "Duplicate", .38f, -.56f, .72f, .44f, DuplicateSelected);
            duplicateButton.description = "Copy the selected crew member with a fresh random name.";
            deleteButton = Button(root, "Delete crew", "Delete", 1.04f, -.56f, .56f, .44f, DeleteSelected);
            deleteButton.description = "Remove the selected crew member from your starting roster.";
            nextButton = Button(root, "Next crew page", ">", 1.52f, -.56f, .36f, .44f, () => ChangePage(1));

            MenuUi.ButtonText(add).transform.localScale = Vector3.one * .011f;
            MenuUi.ButtonText(editButton).transform.localScale = Vector3.one * .011f;
            MenuUi.ButtonText(duplicateButton).transform.localScale = Vector3.one * .010f;
            MenuUi.ButtonText(deleteButton).transform.localScale = Vector3.one * .0105f;

            var done = Button(root, "Close virtual crew", "Done", 0f, -.88f, .82f, .58f, Close);
            done.description = "Return to the Mods panel.";
        }

        private void BuildEditorView()
        {
            editorRoot = new GameObject("Virtual Crew Editor");
            editorRoot.transform.SetParent(transform, false);
            MenuSlide.AttachDepth(editorRoot, owner.FrontSign);
            var root = editorRoot.transform;

            editorTitle = owner.MakeLabel(root, "Crew editor title", "Add Crew", 0f, .88f, .016f);

            nameButton = Button(root, "Crew name", "", -.36f, .62f, 2.35f, .44f, () =>
            {
                typingName = true;
                selectAll = editingMember != null && editingMember.Name.Length > 0;
            });
            nameButton.description = "Click and type to enter a custom name. Press Enter when finished.";

            var randomName = Button(root, "Random crew name", "Random", 1.24f, .62f, .76f, .44f, () =>
            {
                if (editingMember != null)
                    editingMember.Name = ModIntegrations.PickRandomVirtualCrewName();
            });
            MenuUi.ButtonText(randomName).transform.localScale = Vector3.one * .0105f;
            randomName.description = "Pick a random name from Virtual Crew's name list.";

            roleButton = Button(root, "Crew role", "", 0f, .34f, 2.60f, .42f, () => CycleRole(1));
            roleButton.description = "Left-click or scroll down for next role; right-click or scroll up for previous.";

            for (var i = 0; i < 2; i++)
            {
                var slot = i;
                var y = .04f - .28f * i;
                statLabels[i] = owner.MakeLabel(root, "Stat label " + (i + 1), "", -.56f, y, .012f);
                statMinus[i] = Button(root, "Stat minus " + (i + 1), "-", .18f, y, .30f, .40f, () => AdjustRoleStat(slot, -1));
                statValues[i] = owner.MakeLabel(root, "Stat value " + (i + 1), "3", .52f, y, .013f);
                statPlus[i] = Button(root, "Stat plus " + (i + 1), "+", .86f, y, .30f, .40f, () => AdjustRoleStat(slot, 1));
                MenuUi.ButtonText(statMinus[i]).transform.localScale = Vector3.one * .0125f;
                MenuUi.ButtonText(statPlus[i]).transform.localScale = Vector3.one * .0125f;

                // Invisible row hit box on Ignore Raycast so GoPointer buttons stay
                // untouched while Update() can raycast scroll and right-click over the row.
                var hitGo = new GameObject("Stat row hit " + (i + 1));
                hitGo.layer = 2;
                hitGo.transform.SetParent(root, false);
                var visual = statMinus[i].transform.parent;
                hitGo.transform.localPosition = new Vector3(0f, visual.localPosition.y, visual.localPosition.z);
                hitGo.transform.localRotation = visual.localRotation;
                var box = hitGo.AddComponent<BoxCollider>();
                box.size = new Vector3(2.40f, .24f, .05f);
                statHitBoxes[i] = box;
            }

            editorMessage = owner.MakeLabel(root, "Crew editor message", "", 0f, -.52f, .0095f);

            var randomStats = Button(root, "Random stats", "Random Stats", -1.06f, -.84f, 1.04f, .50f, RandomizeStats);
            MenuUi.ButtonText(randomStats).transform.localScale = Vector3.one * .010f;
            randomStats.description = "Roll this crew member's stats randomly from 1 to 5.";

            saveButton = Button(root, "Save crew", "Save", .08f, -.84f, .82f, .54f, SaveEditor);
            saveButton.description = "Save this crew member to your starting roster.";

            var cancel = Button(root, "Cancel crew", "Cancel", 1.06f, -.84f, .82f, .54f, CancelEditor);
            cancel.description = "Discard changes and return to the crew list.";
        }

        internal void Open(List<StartingCrewMember> targetRoster)
        {
            if (targetRoster == null) return;
            roster = targetRoster;
            IsOpen = true;
            editing = false;
            typingName = false;
            selectAll = false;
            editingMember = null;
            editingIndex = -1;
            selectedIndex = roster.Count > 0 ? 0 : -1;
            page = 0;
            listMessage.text = "";
            editorMessage.text = "";
            gameObject.SetActive(true);
            Refresh();
        }

        // Escape (MenuUi.StepBack): stop typing, then Cancel an open crew member,
        // then leave as Done does.
        internal void StepBack()
        {
            if (typingName) { typingName = false; selectAll = false; }
            else if (editing) CancelEditor();
            else { Close(); return; }
            Refresh();
        }

        internal void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            editing = false;
            typingName = false;
            selectAll = false;
            editingMember = null;
            editingIndex = -1;
            gameObject.SetActive(false);
            onClose?.Invoke();
        }

        private void OnDisable()
        {
            typingName = false;
            selectAll = false;
            if (IsOpen)
            {
                IsOpen = false;
                editing = false;
                editingMember = null;
                editingIndex = -1;
            }
        }

        private int PageCount => Math.Max(1, ((roster?.Count ?? 0) + RowsPerPage - 1) / RowsPerPage);

        private void ChangePage(int direction)
        {
            page += direction;
            listMessage.text = "";
        }

        private int CountFirstOfficers(int excludeIndex = -1)
        {
            var count = 0;
            if (roster == null) return 0;
            for (var i = 0; i < roster.Count; i++)
                if (i != excludeIndex && roster[i] != null && roster[i].Role == StartingCrewMember.FirstOfficerRole)
                    count++;
            return count;
        }

        private void SelectRow(int row)
        {
            if (roster == null) return;
            var index = page * RowsPerPage + row;
            if (index < 0 || index >= roster.Count) return;
            selectedIndex = index;
            listMessage.text = "";
        }

        private void BeginAdd()
        {
            editingMember = new StartingCrewMember
            {
                Name = ModIntegrations.PickRandomVirtualCrewName(),
                Role = 0,
                Shift = 0
            };
            RollStats(editingMember);
            editingIndex = -1;
            editing = true;
            editorMessage.text = "";
        }

        private void BeginEdit()
        {
            if (roster == null || selectedIndex < 0 || selectedIndex >= roster.Count) return;
            editingMember = roster[selectedIndex].Copy();
            editingIndex = selectedIndex;
            editing = true;
            editorMessage.text = "";
        }

        private void DuplicateSelected()
        {
            if (roster == null || selectedIndex < 0 || selectedIndex >= roster.Count) return;
            var source = roster[selectedIndex];
            if (source.Role == StartingCrewMember.FirstOfficerRole &&
                CountFirstOfficers() >= StartingCrewMember.MaxFirstOfficers)
            {
                listMessage.text = "Virtual Crew only allows a max of 2 First Officers.";
                return;
            }
            var copy = source.Copy();
            copy.Name = ModIntegrations.PickRandomVirtualCrewName();
            roster.Insert(selectedIndex + 1, copy);
            selectedIndex = selectedIndex + 1;
            page = selectedIndex / RowsPerPage;
            listMessage.text = "Duplicated as " + copy.Name + ".";
        }

        private void DeleteSelected()
        {
            if (roster == null || selectedIndex < 0 || selectedIndex >= roster.Count) return;
            var removed = roster[selectedIndex];
            roster.RemoveAt(selectedIndex);
            if (roster.Count == 0) selectedIndex = -1;
            else if (selectedIndex >= roster.Count) selectedIndex = roster.Count - 1;
            listMessage.text = "Removed " + (string.IsNullOrEmpty(removed.Name) ? removed.RoleLabel : removed.Name) + ".";
        }

        private void CycleRole(int direction)
        {
            if (editingMember == null) return;
            var count = StartingCrewMember.RoleNames.Length;
            var step = direction < 0 ? -1 : 1;
            editingMember.Role = (editingMember.Role + step + count) % count;
        }

        private void AdjustRoleStat(int slot, int delta)
        {
            if (editingMember == null) return;
            StartingCrewMember.GetRoleStatIndices(editingMember.Role, out var first, out var second);
            var statIndex = slot == 0 ? first : second;
            editingMember.SetStat(statIndex, editingMember.GetStat(statIndex) + delta);
        }

        private void RandomizeStats()
        {
            if (editingMember == null) return;
            RollStats(editingMember);
        }

        private static void RollStats(StartingCrewMember member)
        {
            member.Strength = StatRng.Next(StartingCrewMember.MinStat, StartingCrewMember.MaxStat + 1);
            member.Dexterity = StatRng.Next(StartingCrewMember.MinStat, StartingCrewMember.MaxStat + 1);
            member.Constitution = StatRng.Next(StartingCrewMember.MinStat, StartingCrewMember.MaxStat + 1);
            member.Intelligence = StatRng.Next(StartingCrewMember.MinStat, StartingCrewMember.MaxStat + 1);
            member.Wisdom = StatRng.Next(StartingCrewMember.MinStat, StartingCrewMember.MaxStat + 1);
            member.Charisma = StatRng.Next(StartingCrewMember.MinStat, StartingCrewMember.MaxStat + 1);
        }

        private void SaveEditor()
        {
            if (roster == null || editingMember == null) return;
            if (editingMember.Role == StartingCrewMember.FirstOfficerRole &&
                CountFirstOfficers(editingIndex) >= StartingCrewMember.MaxFirstOfficers)
            {
                editorMessage.text = "Virtual Crew only allows a max of 2 First Officers.";
                return;
            }
            var clean = StartingCrewMember.CleanName(editingMember.Name);
            editingMember.Name = clean.Length > 0 ? clean : ModIntegrations.PickRandomVirtualCrewName();
            if (editingIndex >= 0 && editingIndex < roster.Count)
            {
                roster[editingIndex] = editingMember;
                selectedIndex = editingIndex;
            }
            else
            {
                roster.Add(editingMember);
                selectedIndex = roster.Count - 1;
            }
            page = selectedIndex / RowsPerPage;
            editing = false;
            editingMember = null;
            editingIndex = -1;
            listMessage.text = "";
        }

        private void CancelEditor()
        {
            editing = false;
            editingMember = null;
            editingIndex = -1;
            editorMessage.text = "";
        }

        private void Refresh()
        {
            if (!IsOpen) return;
            listRoot.SetActive(!editing);
            editorRoot.SetActive(editing);
            if (editing) RefreshEditor();
            else RefreshList();
        }

        private void RefreshList()
        {
            var count = roster?.Count ?? 0;
            if (page < 0) page = 0;
            if (page >= PageCount) page = PageCount - 1;
            if (selectedIndex >= count) selectedIndex = count - 1;

            if (string.IsNullOrEmpty(listMessage.text))
            {
                listMessage.text = count == 0
                    ? "No starting crew configured. Press Add to create one."
                    : count == 1
                        ? "1 crew member in starting roster."
                        : $"{count} crew members in starting roster (page {page + 1}/{PageCount}).";
            }

            var start = page * RowsPerPage;
            for (var i = 0; i < rows.Length; i++)
            {
                var index = start + i;
                var hasRow = index < count;
                rows[i].transform.parent.gameObject.SetActive(hasRow);
                if (!hasRow) continue;
                var m = roster[index];
                var displayName = string.IsNullOrEmpty(m.Name) ? "(Random)" : m.Name;
                var prefix = index == selectedIndex ? "> " : "";
                MenuUi.SetButtonText(rows[i], $"{prefix}{displayName} - {m.RoleLabel} ({m.StatSummary})");
                MenuUi.ButtonText(rows[i]).transform.localScale = Vector3.one * .0090f;
            }

            var hasSelection = selectedIndex >= 0 && selectedIndex < count;
            MenuUi.SetEnabled(previousButton, page > 0);
            MenuUi.SetEnabled(nextButton, page + 1 < PageCount);
            MenuUi.SetEnabled(editButton, hasSelection);
            MenuUi.SetEnabled(duplicateButton, hasSelection);
            MenuUi.SetEnabled(deleteButton, hasSelection);
        }

        private void RefreshEditor()
        {
            if (editingMember == null) return;
            editorTitle.text = editingIndex >= 0 ? "Edit Crew" : "Add Crew";
            var nameText = editingMember.Name ?? "";
            if (typingName)
                nameText = (selectAll ? "[" + nameText + "]" : nameText) + "|";
            else if (nameText.Length == 0)
                nameText = "(Random)";
            MenuUi.SetButtonText(nameButton, "Name: " + nameText);
            MenuUi.ButtonText(nameButton).transform.localScale = Vector3.one * .0105f;

            MenuUi.SetButtonText(roleButton, "Role: " + editingMember.RoleLabel);
            MenuUi.ButtonText(roleButton).transform.localScale = Vector3.one * .011f;

            StartingCrewMember.GetRoleStatIndices(editingMember.Role, out var first, out var second);
            var pair = new[] { first, second };
            for (var i = 0; i < 2; i++)
            {
                var statIndex = pair[i];
                var val = editingMember.GetStat(statIndex);
                statLabels[i].text = StartingCrewMember.StatFullNames[statIndex];
                statValues[i].text = val.ToString(CultureInfo.InvariantCulture);
                MenuUi.SetEnabled(statMinus[i], val > StartingCrewMember.MinStat);
                MenuUi.SetEnabled(statPlus[i], val < StartingCrewMember.MaxStat);
            }

            var tooManyFirstOfficers = editingMember.Role == StartingCrewMember.FirstOfficerRole &&
                CountFirstOfficers(editingIndex) >= StartingCrewMember.MaxFirstOfficers;
            MenuUi.SetEnabled(saveButton, !tooManyFirstOfficers);
            editorMessage.text = tooManyFirstOfficers
                ? "Virtual Crew only allows a max of 2 First Officers."
                : "";
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (!Application.isFocused)
            {
                if (typingName) { typingName = false; Refresh(); }
                return;
            }
            if (!editing && PageCount > 1)
            {
                var scroll = Input.mouseScrollDelta.y;
                if (scroll < -.01f && page + 1 < PageCount) { ChangePage(1); Refresh(); }
                else if (scroll > .01f && page > 0) { ChangePage(-1); Refresh(); }
            }
            if (editing && editingMember != null)
            {
                HandleEditorPointerInput();
            }
            if (!editing || !typingName || editingMember == null) return;
            // MenuUi.StepBack owns Escape; no typing this frame.
            if (Input.GetKeyDown(KeyCode.Escape)) return;
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.A))
                selectAll = true;
            var current = editingMember.Name ?? "";
            var changed = false;
            foreach (var character in Input.inputString)
            {
                if (character == '\n' || character == '\r')
                {
                    typingName = false;
                    selectAll = false;
                    Refresh();
                    return;
                }
                if (character == '\b')
                {
                    current = selectAll || current.Length == 0 ? "" : current.Substring(0, current.Length - 1);
                    selectAll = false;
                    changed = true;
                }
                else if (!char.IsControl(character) && (selectAll ? 0 : current.Length) < StartingCrewMember.MaximumNameLength)
                {
                    current = (selectAll ? "" : current) + character;
                    selectAll = false;
                    changed = true;
                }
            }
            if (Input.GetKeyDown(KeyCode.Delete))
            {
                current = "";
                selectAll = false;
                changed = true;
            }
            if (changed)
            {
                editingMember.Name = current;
                RefreshEditor();
            }
        }

        private void HandleEditorPointerInput()
        {
            var rightClick = Input.GetMouseButtonDown(1);
            var scroll = Input.mouseScrollDelta.y;
            var scrolled = Mathf.Abs(scroll) > .01f;
            if (!rightClick && !scrolled) return;

            var cam = MouseButtonPointer.instance != null
                ? UiCameraField?.GetValue(MouseButtonPointer.instance) as Camera : null;
            if (cam == null) return;
            var ray = cam.ScreenPointToRay(Input.mousePosition);

            var roleCol = roleButton != null ? roleButton.GetComponent<Collider>() : null;
            if (roleCol != null && roleCol.Raycast(ray, out _, 100f))
            {
                typingName = false;
                if (rightClick) CycleRole(-1);
                else CycleRole(scroll < 0f ? 1 : -1);
                RefreshEditor();
                return;
            }

            for (var i = 0; i < statHitBoxes.Length; i++)
            {
                var box = statHitBoxes[i];
                if (box != null && box.Raycast(ray, out _, 100f))
                {
                    typingName = false;
                    if (rightClick) AdjustRoleStat(i, -1);
                    else AdjustRoleStat(i, scroll > 0f ? 1 : -1);
                    RefreshEditor();
                    return;
                }
            }
        }
    }
}
