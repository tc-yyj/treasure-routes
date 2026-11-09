using System;
using System.IO;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    public sealed class SaveSlotInfo
    {
        public string path, timeLabel = "", details = "尚无存档", warning = "";
        public bool exists, readable, recoveredFromBackup;
    }

    public static class ManualSaveSlots
    {
        public const int Count = 3;

        public static string PathFor(string automaticPath, int slot)
        {
            if (slot < 1 || slot > Count) throw new ArgumentOutOfRangeException("slot");
            // Slot one intentionally retains the previous version's filename.
            return Path.Combine(Path.GetDirectoryName(automaticPath),
                slot == 1 ? "manual-slot.json" : "manual-slot-" + slot + ".json");
        }

        public static bool Exists(string path)
        { return !string.IsNullOrEmpty(path) && (File.Exists(path) || File.Exists(path + ".bak")); }

        public static SaveSlotInfo ReadInfo(string path)
        {
            var info = new SaveSlotInfo { path = path, exists = Exists(path) };
            if (!info.exists) return info;
            Campaign saved; string error;
            info.readable = CampaignSaveStore.TryLoad(path, out saved, out error);
            info.warning = error;
            info.recoveredFromBackup = info.readable && !string.IsNullOrEmpty(error) && error.Contains("已读取上一份有效备份");
            string datedPath = info.recoveredFromBackup ? path + ".bak" : path;
            try { info.timeLabel = File.GetLastWriteTime(datedPath).ToString("yyyy-MM-dd HH:mm:ss"); }
            catch { info.timeLabel = "时间不可用"; }
            if (!info.readable) { info.details = "无法读取 · 原文件已保留"; return info; }
            info.details = World.Ports[saved.port].name + " · " + saved.gold + " 金 · " + saved.fleet.Count
                + " 艘 · 已攻克 " + saved.clearedOutposts.Count + "/" + World.Ports.Length;
            if (info.recoveredFromBackup) info.details += " · 使用备份";
            return info;
        }
    }

    public partial class TreasureGame
    {
        int pendingManualSlot = 1;
        string saveMenuReturnOverlay = "", saveConfirmReturnOverlay = "saveMenu", pendingSaveLabel = "存档";
        SaveSlotInfo[] manualSlotInfos;
        SaveSlotInfo automaticSlotInfo;
        bool CanWriteManualSave { get { return !showTitleScreen && mode == "map" && !navalLab && sailing < 0; } }
        string ManualSavePath(int slot) { return ManualSaveSlots.PathFor(saveFile, slot); }

        void RefreshSaveMenu()
        {
            manualSlotInfos = new SaveSlotInfo[ManualSaveSlots.Count];
            for (int index = 0; index < manualSlotInfos.Length; index++)
                manualSlotInfos[index] = ManualSaveSlots.ReadInfo(ManualSavePath(index + 1));
            automaticSlotInfo = ManualSaveSlots.ReadInfo(saveFile);
        }

        void OpenSaveMenu()
        {
            if (navalLab) return;
            if (overlay != "saveMenu" && overlay != "loadConfirm" && overlay != "saveOverwrite")
                saveMenuReturnOverlay = overlay;
            if (mode == "battle" && battle != null && battle.Defeated) saveMenuReturnOverlay = "defeat";
            RefreshSaveMenu(); overlay = "saveMenu";
        }

        void CloseSaveMenu()
        {
            overlay = mode == "battle" && battle != null && battle.Defeated ? "defeat" : saveMenuReturnOverlay;
            pendingSavePath = null;
        }

        void RequestManualSave(int slot)
        {
            if (!CanWriteManualSave || slot < 1 || slot > ManualSaveSlots.Count) return;
            pendingManualSlot = slot; pendingSavePath = ManualSavePath(slot); pendingSaveLabel = "手动槽 " + slot;
            saveConfirmReturnOverlay = "saveMenu";
            if (ManualSaveSlots.Exists(pendingSavePath)) overlay = "saveOverwrite";
            else WriteManualSave(slot);
        }

        void RequestSlotLoad(int slot)
        {
            if (navalLab || slot < 0 || slot > ManualSaveSlots.Count) return;
            string path = slot == 0 ? saveFile : ManualSavePath(slot);
            if (!ManualSaveSlots.Exists(path)) return;
            pendingSavePath = path; pendingSaveLabel = slot == 0 ? "自动进度" : "手动槽 " + slot;
            saveConfirmReturnOverlay = mode == "battle" && battle != null && battle.Defeated ? "defeat" : "saveMenu";
            overlay = "loadConfirm";
        }

        void CancelSaveConfirmation()
        { overlay = saveConfirmReturnOverlay; pendingSavePath = null; }

        void ConfirmManualOverwrite()
        {
            if (overlay != "saveOverwrite") return;
            WriteManualSave(pendingManualSlot); overlay = "saveMenu";
        }

        void ConfirmSlotLoad()
        {
            if (overlay != "loadConfirm" || string.IsNullOrEmpty(pendingSavePath)) return;
            RestoreCampaign(pendingSavePath);
        }

        void DrawSaveMenu()
        {
            if (manualSlotInfos == null || automaticSlotInfo == null) RefreshSaveMenu();
            Text(new Rect(430, 235, 740, 43), "航程存档", 31, Paper,true);
            Text(new Rect(430, 287, 740, 51), CanWriteManualSave
                ? "三个手动槽由你保存，自动进度单独记录。\n保存舰队、战损、星级、船长和据点进度。"
                : showTitleScreen ? "选择自动进度或任一手动槽，继续此前的航程。\n主界面仅读取，进入航程后可在港口保存。"
                : "战斗中可读取港口存档；返回港口后才能保存。\n读取会放弃当前战斗，回到所选存档的港口。", 18, Muted);
            for (int slot = 1; slot <= ManualSaveSlots.Count; slot++)
            {
                var info = manualSlotInfos[slot - 1]; float y = 349 + (slot - 1) * 82;
                Box(new Rect(430, y, 740, 74), Hex("182e31")); Outline(new Rect(430, y, 740, 74), LineColor);
                Text(new Rect(442, y + 8, 140, 25), "手动槽 " + slot, 20, Gold);
                Text(new Rect(585, y + 11, 345, 22), info.exists ? info.timeLabel : "空槽", 15, Muted);
                Text(new Rect(442, y + 39, 480, 30), info.details, 16, info.readable ? Paper : Muted);
                if (Button(new Rect(935, y + 17, 108, 40), "保存", CanWriteManualSave)) RequestManualSave(slot);
                if (Button(new Rect(1051, y + 17, 107, 40), "读取", info.exists)) RequestSlotLoad(slot);
            }
            Box(new Rect(430, 601, 740, 73), Hex("182e31"));
            Text(new Rect(442, 609, 143, 25), "自动进度", 19, Blue);
            Text(new Rect(585, 612, 345, 22), automaticSlotInfo.exists ? automaticSlotInfo.timeLabel : "尚无记录", 15, Muted);
            Text(new Rect(442, 640, 598, 27), automaticSlotInfo.details, 16, Muted);
            if (Button(new Rect(1051, 618, 107, 40), "读取", automaticSlotInfo.exists)) RequestSlotLoad(0);
            Text(new Rect(430, 691, 527, 51), string.IsNullOrEmpty(lastSaveError) ? notice : lastSaveError, 15, Gold);
            string closeLabel = showTitleScreen ? "返回主界面" : mode == "battle" && battle != null && battle.Defeated ? "返回失败界面"
                : mode == "battle" ? "返回海战" : saveMenuReturnOverlay == "challengeBrief" ? "返回战前准备" : "返回航海图";
            if (Button(new Rect(982, 692, 188, 44), closeLabel, true, true)) CloseSaveMenu();
        }
    }
}
