# LOL語音切換

> [!WARNING]
> **LOL版本16.24起，這個工具已經無法使用。**

讓《英雄聯盟》（台服）**介面維持中文，角色的語音與廣播（首殺、雙殺等）改成韓文**的小工具。

<img src="images/screenshot.png" alt="程式畫面" width="265">

### 示範影片（中文介面、韓文語音）

https://github.com/user-attachments/assets/d88a8bb9-6c53-4ffa-943a-8bbc2ac9da19

## 下載

到右側的 **[Releases](../../releases/latest)** 下載`LOL-Voice-Switch.zip`，或按 **[這裡下載](https://github.com/powber-21/lol-korean-voice/releases/latest/download/LOL-Voice-Switch.zip)**。

> 第一次開啟時，可能會顯示「Windows已保護您的電腦」。按「其他資訊」→「仍要執行」即可。程式的完整原始碼在`src`資料夾。

## 第一次使用

1. 對下載的ZIP檔按右鍵→ **解壓縮全部**。（程式大約需要8GB空間放語音檔案。）
2. 打開程式`LOL語音切換.exe`，按「變更」選擇League of Legends的安裝路徑。
3. 按「更新中文」建立中文備份。
4. 照程式的提示：打開Riot Client並登入，進入英雄聯盟設定，把遊戲語言改成「韓文」，等遊戲下載，下載完成後按「更新韓文」。
5. 再把遊戲語言改回「中文（台灣）」，恢復中文介面。

兩個更新按鈕都出現✓代表完成。

## 平常使用

什麼都不用做，程式會在背景自動切換：

- **進到大廳**→自動換成韓文語音
- **關掉遊戲**→自動換回中文檔案（避免下次開遊戲時Riot自動重新下載中文）

主畫面的「中文」「韓文」按鈕用來選擇預設語音，程式會記住你的選擇。

按視窗的X會縮到右下角繼續執行；若要完全關閉，請在圖示按右鍵→「結束」。

右上角的齒輪可以設定：預設語音、開機時自動開啟、按鈕音效。

## 若版本更新

改版後畫面會出現提示，照前面步驟，按「更新中文」與「更新韓文」即可。

## 需求

- Windows 10/11
- 台服（遊戲語言為「中文（台灣）」）

## 原理

程式把語音檔換成官方的韓文語音檔（`ko_KR`），介面文字檔不動，所以介面維持中文。

## 風險說明

這個工具會替換遊戲檔案，**不是Riot官方支援的做法**。目前沒有已知因替換語音檔而被處罰的案例，但無法保證，請自行評估是否使用。

## 聲明

LOL 語音切換 was created under Riot Games' "Legal Jibber Jabber" policy using assets owned by Riot Games. Riot Games does not endorse or sponsor this project.

本專案依照Riot Games的「Legal Jibber Jabber」政策製作，使用了Riot Games擁有的素材。本專案未獲Riot Games背書或贊助。本專案免費提供，不包含任何遊戲檔案。
