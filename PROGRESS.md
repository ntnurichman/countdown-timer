# 專案進度

## 目前狀態

- 已建立 Windows 桌面捷徑，指向專案中的 [倒數計時器.exe](倒數計時器.exe)。
- 已將 `倒數計時器.exe` 複製到 Windows 桌面，確認檔案與專案版本相同，並實際從桌面執行檔啟動視窗。
- 第一版預設置頂及 5 分鐘，提供 1、5、10、25 分鐘快選。歸零時播放 Windows 系統提示音。
- 已編譯執行檔並驗證置頂切換、視窗位置與縮放、快選、輸入驗證、開始、暫停、加 1 分鐘及歸零畫面。實際喇叭音量由 Windows 控制。
- 已依 [Google Stitch 設計稿](.stitch/designs/countdown.png) 更新介面。新版使用自訂標題列、等寬數字、進度條與突出顯示的開始按鈕。

## 收工交接

- 新版已重新編譯為單一執行檔，並實測原有桌面捷徑可啟動新版。Stitch 的 [HTML 原稿](.stitch/designs/countdown.html) 留在專案內供版面比對。
- 新版回歸驗證通過，涵蓋視窗縮放、最小尺寸佈局、置頂、四組快選、輸入驗證、開始、暫停、繼續、加時及歸零。
- 已確認 Windows 提示音檔存在，尚未確認喇叭實際出聲。下次由 [待辦](TODO.md) 的 5 秒試音開始。

## 5 秒試音

- 開啟專案中的執行檔，以 `0:05` 開始倒數。已觀察到剩餘時間縮短、進度條消退，歸零時顯示 `00:00:00` 與「時間到」。
- 目前的工具無法擷取系統音訊，喇叭是否實際出聲仍待人耳確認。

## GitHub

- 已建立私人 repo [ntnurichman/countdown-timer](https://github.com/ntnurichman/countdown-timer)，使用 `main` 分支與 GitHub `noreply` 提交者地址。
- 已核對待提交檔案，並用 `git check-ignore` 確認 `.gitignore` 會排除 `.env` 和常見金鑰檔。
- 依使用者要求將 repo 改為公開，已在 GitHub 設定與 repo 首頁確認顯示 `Public`。
