# Nhật Ký Đóng Góp Kỹ Thuật — GemVii (Tháng 09/2026 – Tháng 12/2026)

> **Phạm vi tài liệu:** Tài liệu này tổng hợp chi tiết **riêng toàn bộ phần đóng góp của GemVii** trong dự án đồ án tốt nghiệp `CardGameMajorProject` (trích xuất đối chiếu trực tiếp từ lịch sử Git `git log --author="GemVii"` và nhật ký phân tích lỗi / kiểm thử), trình bày theo trình tự thời gian kèm quyết định kiến trúc, nguyên nhân gốc rễ (root cause), giải pháp cài đặt và minh chứng kiểm thử để phục vụ viết báo cáo tại `Docs/BaoCao_DoAnTotNghiep_HCMUT/`.

---

## 1. Tổng Quan Phạm Vi Phụ Trách Của GemVii

- **Giai đoạn thực hiện:** `18/09/2026 – 05/12/2026` (24 commits chức năng trọng tâm, Pull Requests `#1, #3, #4, #5, #6, #8, #9, #14, #15, #17, #18`).
- **Các phân hệ cốt lõi phụ trách:**
  1. **Kiến trúc Mạng Co-op LAN Host-Authoritative (30Hz):** Thiết kế mô hình *Single Source of Truth* (`HostCombatSession`, `ServerCombatEngine`, `ActionValidator`, hệ thống DTO & Action Contracts).
  2. **Chuyển đổi tầng mạng (Migration) Unity NGO → FishNet 4.7.4 (Tugboat UDP):** Thiết kế giao thức gói tin nhị phân `IBroadcast`, tách rời tầng gameplay khỏi thư viện mạng.
  3. **Lobby LAN, Quản lý Phòng & Xác thực hiện diện (`IsInRoom`):** `LobbyNetworkController`, LAN Discovery, đồng bộ danh sách thành viên, heartbeat 1.5s & tự động loại bỏ Client ma sau 5s.
  4. **Đồng bộ Wave Combat, Triệu hồi Boss/Quái & Data-Driven Encounters:** `EnemyWaveManager`, `EnemyCombatEntity`, `SummonBoss` bảo toàn Behavior Tree & kỹ năng Boss.
  5. **Đồng bộ Bản đồ Server-Authoritative & Node `Secret` / `Shop`:** Đóng gói toàn bộ đồ thị bản đồ (`PackedMapData`), đồng bộ kết quả roll node `Secret` (`ResolvedRoomTypeCode`), bộ đếm 30s chạy nền chống AFK, khóa chuyển node khi mở Pack / chỉnh Deck.
  6. **Giao diện Dark Fantasy, Hệ thống Settings & Luồng Victory / Defeat / Disconnect:** `DarkFantasyGuiTheme`, `GameSettingsManager`, `InGameSettingsController` (phím `ESC`, không dừng thời gian), hộp thoại Chiến thắng / Thất bại / Mất kết nối 3 giây.
  7. **Kiểm thử tự động & Báo cáo Đồ án LaTeX:** Xây dựng 2 bộ kiểm thử tự động (`NetworkValidationAndDeckTests.cs` — 24–25 tests; `MultiplayerSyncRegressionTests.cs` — 28 tests) và tái cấu trúc báo cáo LaTeX phân cấp chuẩn Overleaf.

---

## 2. Tháng 09/2026 — Nền Tảng Authoritative Networking, Lobby LAN & Đội Hình 4 Người

### 2.1. `18/09/2026` — `293eda3` (PR #1): Xây dựng tầng mạng Authoritative & Phiên chiến đấu Server
- **Kiến trúc triển khai:**
  - Thiết kế mô hình **Host-Authoritative** với `HostCombatSession` (`618` dòng) làm *Single Source of Truth* chạy vòng lặp mô phỏng `30Hz`, quản lý `PlayerSessionState`, `BossSessionState` và phát sinh `GameSnapshotDto`.
  - Xây dựng tầng xác thực hành động phía Server gồm `IActionValidator`, `IActionValidationContext`, `ActionValidator` (`311` dòng) và `ValidationResult` — kiểm tra tính hợp lệ của mỗi lệnh đánh bài (quyền sở hữu lá bài, thời gian hồi chiêu, trạng thái sống/chết của người chơi & mục tiêu).
  - Định nghĩa bộ **Action Contracts** (`IGameAction`, `GameActionType`, `PlayCardAction`, `CastLeaderSkillAction`, `PassTurnOrDiscardAction`) và bộ **Network DTOs** (`GameSnapshotDto`, `PlayerNetworkDto`, `BossNetworkDto`, `HandCardNetworkDto`, `CombatEventDto`, `StatusEffectNetworkDto`).
  - Triển khai `ServerCombatEngine` (`179` dòng), `NetworkConnectionManager` (`518` dòng), `NetworkActionDispatcher` (`223` dòng), `NetworkCombatBridge` (`356` dòng — hòa giải HP/Break/Cooldown phía Client theo Snapshot) và `NetworkHUD`.
  - Tạo scene kiểm thử chiến đấu mạng `BossWithBT_Viet.unity` và bộ kiểm thử tự động đầu tiên `NetworkValidationAndDeckTests.cs` (`597` dòng).

### 2.2. `23/09/2026` — `3c25118` (PR #3): Luồng Phòng chờ LAN (`Lobby_Viet`) & Xử lý Ngắt kết nối
- Thiết lập `Lobby_Viet` làm điểm khởi chạy chính thay vì vào thẳng scene đánh nhau.
- Xây dựng `LobbyNetworkController` và `LobbyLaunchConfig` để lưu vai trò (Host/Client), địa chỉ IP/Port, xác thực kết nối trước khi chuyển cảnh; nếu kết nối ban đầu thất bại sẽ tự động điều hướng về Lobby kèm thông báo lỗi thay vì để người chơi kẹt ở trạng thái hỏng.
- Cập nhật `NetworkHUD` hiển thị thông tin phòng/thành viên, nút `Return to Lobby` và trạng thái mất kết nối.

### 2.3. `23/09/2026` — `97e0c80` (PR #4): Hiển thị Đồng đội từ xa (`RemotePlayerCombatVisual`) & Đội hình 4 Vị trí
- Xây dựng `RemotePlayerCombatVisual` (prefab + tài nguyên hiển thị) để mỗi người chơi nhìn thấy đồng đội trên sân đấu.
- Định nghĩa đội hình 4 vị trí cố định (`PartySlots`) và bảng 4 màu phân biệt (`PlayerColors`).
- Mở rộng `NetworkCombatBridge` tự động spawn/căn chỉnh vị trí đồng đội và hòa giải trạng thái từ Snapshot; cập nhật `NetworkActionDispatcher` & `NetworkConnectionManager` đồng bộ danh sách thành viên trong phòng (`BroadcastRoomMembers`).
- Bổ sung logic Boss AOE / chu kỳ tấn công, cải tiến `EntityWorldHealthBarUI`, giao diện phòng chờ (tạo phòng / vào phòng / rời phòng / bắt đầu) và unit test cho đội hình & hành vi Boss.

---

## 3. Tháng 10/2026 — Wave Combat, Deck Selection, Chuyển Đổi Sang FishNet & Data-Driven Encounters

### 3.1. `06/10/2026` — `df78db3`: Luồng Chiến đấu theo đợt (`WaveCombat_Viet`) & Triệu hồi Quái
- Xây dựng scene `WaveCombat_Viet.unity` cùng bộ preset dữ liệu cho quái thường (`Creep`), tinh anh (`EliteCreep`) và `Boss`.
- Triển khai `EnemyWaveManager` và `EnemyCombatEntity` xử lý triệu hồi quái do Host quyết định, đồng bộ HP / Break Gauge / trạng thái chết qua `EnemyNetworkDto` và dọn dẹp đồng bộ phía Client.
- Mở rộng Lobby cho phép Host chọn chế độ chơi (**Wave Combat** hoặc **Boss Raid**).

### 3.2. `07/10/2026` — `26720bd` (PR #5): Luồng Chọn Bộ Bài (`DeckSelection`) & Ổn định Wave Combat
- Xây dựng luồng chọn Thủ lĩnh và bộ bài 20 lá (hỗ trợ lưu lựa chọn, bộ bài mẫu `prebuilt decks`) trước khi chuyển vào scene chiến đấu.
- Ổn định đồng bộ triệu hồi & tử vong của quái, bổ sung kiểm tra kết thúc trận đấu và trạng thái sẵn sàng bộ bài giữa các người chơi.

### 3.3. `21/10/2026` — `041fee3` (PR #6): Chuyển đổi toàn bộ tầng mạng từ Unity NGO sang FishNet 4.7.4
- **Động lực kỹ thuật:** Loại bỏ overhead tuần tự hóa chuỗi JSON (`JsonUtility`) và ràng buộc `NetworkObject` của Unity NGO, chuyển sang **FishNet 4.7.4 (Tugboat UDP)** với cơ chế `IBroadcast` nhị phân tự động sinh mã nguồn (IL weaving).
- **Cài đặt:**
  - Tái cấu trúc `NetworkActionDispatcher` sử dụng các struct `IBroadcast` nhị phân.
  - Chuyển `NetworkConnectionManager` sang `FishNet.NetworkManager`, các sự kiện `ServerManager` / `ClientManager` và cơ chế chuyển cảnh đồng bộ `LoadGlobalScenes`.
  - Tách rời hoàn toàn phụ thuộc thư viện mạng khỏi `EnemyWaveManager`, `DeckSelectionController`, `PlayerDeckController`, `NetworkCombatBridge` và `DebugSummonUI`.
  - Bổ sung Unit Test #24 kiểm chứng FishNet binary broadcast roundtrip (**24/24 tests PASS**).

### 3.4. `21/10/2026` — `c3877cd`: Đồng bộ Chọn Bản đồ (Map Selection) qua Mạng
- Xây dựng giao thức `MapStateBroadcast` và `RequestMapState` để đồng bộ bản đồ giữa Host và Clients (Seed, trạng thái mở/đóng, đồng hồ đếm ngược, tự động chọn khi hết giờ, tiến độ tầng/phòng).
- Bổ sung banner đếm ngược trên `MapSelectionUI` và cưỡng chế quyền chỉ Host mới được chọn node tiếp theo.

### 3.5. `28/10/2026` — `a8c5245`: Hệ thống Encounter theo Dữ liệu (`Data-Driven Map Encounters`)
- Gán danh sách `encounterIds` (quái thường / tinh anh / boss) cho từng node bản đồ, triệu hồi đúng preset kèm chỉ số, kỹ năng, visual và thanh Break.
- Đồng bộ dữ liệu quái & bộ đếm thời gian ra đòn (`AttackTimerRemaining`, `AttackInterval`) qua mạng, hỗ trợ hiển thị Boss UI cho quái động.

---

## 4. Nửa Đầu Tháng 11/2026 — Bảo Toàn Boss Behavior Tree, Đồng Bộ Deck Authoritative & Giao Diện Dark Fantasy

### 4.1. `07/11/2026` — `7ec34c2`: Tách `SummonBoss` & Bảo toàn Behavior Tree của Boss
- Tách logic triệu hồi Boss thành hàm `SummonBoss` riêng biệt trong `EnemyWaveManager`, giữ nguyên `BossCombatEntity` và `BehaviorGraphAgent` thay vì ép về `EnemyCombatEntity` thường.
- Bổ sung `BossCombatEntity.Initialize(...)` nạp động chỉ số, tỉ lệ scale và màu sắc từ `BossesSO`.
- Định tuyến yêu cầu triệu hồi qua `NetworkActionDispatcher.RequestSummon`, tự động spawn/hòa giải Boss động phía Client qua `NetworkCombatBridge` và xử lý vòng đời khi Boss chết (`HandleBossDied`).

### 4.2. `10/11/2026` — `987de00` (PR #6): Đồng bộ Bộ Bài Authoritative & Nâng cấp Lobby UX
- Hòa giải tay bài và dự đoán ra bài phía Client với Server Snapshot, cải thiện quản lý kết nối/phòng, mở rộng chỉnh sửa bộ bài & cài đặt ngay trong Lobby, đồng thời sửa lỗi gắn kết visual và phản hồi combat.

### 4.3. `11/11/2026` (`38a4c32`, `d3af900`, `60c6038`, `df80ed8` — PR #8–#9): Sửa Animation/Input & Luồng Chiến Thắng (`Victory`)
- Sửa lỗi animation và lỗi xung đột input trong trận.
- Xây dựng hộp thoại **Chiến Thắng (`Victory`)** khi hạ Boss cuối trong `WaveCombat_Viet` (kèm thưởng xu `PlayerInventoryManager.AddCoins`) và cơ chế reset bản đồ sau khi thắng để quay về phòng chờ.

### 4.4. `15/11/2026` (`cc493e1`, `1632d91`): Xây dựng Giao diện Dark Fantasy
- Tạo hệ thống giao diện dùng chung `DarkFantasyGuiTheme` (font tùy biến, icon, artwork) và áp dụng/đánh bóng đồng bộ trên màn hình Lobby, Deck Selection và Victory Dialog.

---

## 5. Cuối Tháng 11/2026 — Hệ Thống Settings, Báo Cáo LaTeX Overleaf & Đại Phẫu Đồng Bộ Multiplayer

### 5.1. `25/11/2026` — `9a8771f` (PR #15): Hợp nhất Deck Builder, Hệ thống Settings thực tế & Badge thẻ `NEW`
- Giới hạn `NetworkHUD` (`[NETWORK LAN CONTROLLER]`) chỉ hiện trong Unity Editor (`#if UNITY_EDITOR`) và bật/tắt gọn bằng phím `F2`.
- Triển khai `GameSettingsManager` lưu và áp dụng thực tế tại `Lobby_Viet`: **Tên chiến binh**, **Âm lượng tổng**, **Fullscreen**, **Giới hạn FPS (60/120/Unlimited)**; loại bỏ trường Default Port thừa và lan truyền tên chiến binh sang `PlayerCombatEntity`, `NetworkConnectionManager`, `NetworkCombatBridge`.
- Xây dựng `InGameSettingsController` trong `WaveCombat_Viet` (không dừng `Time.timeScale`, không cho đổi tên chiến binh giữa trận, không có nút thoát về Lobby giữa chừng).
- Thay thế `DeckEditorPanel` cũ trong Lobby bằng `DeckBuilderView.prefab` hợp nhất từ `WaveCombat_Viet`, đồng thời gắn badge `NEW` và đẩy các lá mới mở gói lên đầu danh sách (tự xóa khi sang node tiếp theo).

### 5.2. `25/11/2026` — `74c4f8e`: Chọn Bản đồ có Thời hạn (30s) & Tái cấu trúc Báo cáo Đồ án LaTeX
- Giữ đồng hồ chọn bản đồ 30s chạy liên tục kể cả khi người chơi mở Deck Builder, đồng bộ node chọn trước (hiệu ứng nhấp nháy) giữa Host & Client, và tự động hoàn tác bài chưa lưu + chuyển phòng khi hết giờ.
- Tinh giản giao diện trong trận: bỏ nút Settings góc trên trái, mở trực tiếp bằng phím `ESC`.
- Gộp 2 báo cáo rời rạc thành cấu trúc thư mục LaTeX phân cấp chuẩn Overleaf tại `Docs/BaoCao_DoAnTotNghiep_HCMUT/` (`Dissertation.tex`, `chapters/Chapter1..5.tex`, `Images/`, `bkthesis.sty`, `cs.sty`, `refs.bib`) và biên dịch kiểm chứng sạch bằng `xelatex` + `bibtex`.

### 5.3. `25/11/2026` — `b437856` (PR #17): Bản sửa lớn Đồng bộ Multiplayer & Bộ Kiểm thử Hồi quy (14 tests)
- **Tay bài & Tên người chơi:** Chuyển các trường mảng `string[]` sang chuỗi đóng gói (`PackedPlayerNames`, `PackedDeckCardIds`) để tuần tự hóa nhị phân FishNet ổn định 100%; cô lập `PlayerPrefs` riêng cho ParrelSync Clone (`Lobby_PlayerName_Clone`).
- **Sửa Client mất 5 lá bài trên tay:** Xóa `UIViewManager.HasActiveScreen` khi đóng Map, chặn snapshot rỗng tạm thời xóa tay bài Client và thêm cơ chế tự phục hồi trong `CardHandSplineVisual`.
- **Đồng bộ Khiên (Shield) & Animation toàn diện:** Bổ sung `RemotePlayerCombatVisual.SyncShield`, bảo toàn HP/Shield của Host trong `HostCombatSession.ExecutePlayCard`; phát animation cho **mọi loại thẻ** (`Attack`, `Shield`, `Heal`, `Buff`) qua `CardPlayed`, `ShieldApplied`, `HealApplied` mà không bị snapshot 30Hz cắt ngang tween (`_isPlayingCastTween`, `_lastLocalSlotIndex`).
- **Mở Pack thưởng cho Client & Chống Host AFK:** Chuyển đăng ký event `MapSelectionUI` sang `Awake`/`OnDestroy`, giữ Map hiển thị cho Client khi Host chỉnh deck (`EffectiveBroadcastMapOpen`), và chạy bộ đếm 30s nền liên tục trên Host (`StartBackgroundTimerSessionIfNotActive`, tick từ `CombatViewSystemBootstrapper.Update()`).
- **Khởi tạo bộ kiểm thử hồi quy:** Tạo `MultiplayerSyncRegressionTests.cs` (`980` dòng, 14 testcase tự động, sửa rò rỉ `Remote_Player_*` bằng `CleanupBridgeRemotes`).

### 5.4. `28/11/2026` — `41e4445` (PR #18): Sửa Cooldown Boss Rush → Wave Combat, Client Shop Pack & Khóa chuyển Node
- **Lệch thời gian hồi chiêu:** Bổ sung `HostCombatSession.ResetForNewMatch()` và `PlayerSessionState.ClearStatuses()` khi vào trận mới; thêm `PlayerDeckController.ShouldTickLocally()` trả về `false` trên Host khi `HostCombatSession` đang hoạt động để loại bỏ lỗi Host double-tick cooldown nhanh gấp 2 lần.
- **Client mở Pack tại node `Shop`:** Bổ sung nhánh xử lý `RoomType.Shop` trong `MapSelectionUI.HandleClientMapStateUpdated` và đảm bảo khởi tạo `PackOpeningView` trong `MapManager.HandleShopNodeSelection()`.
- **Khóa chuyển node từ lúc mở Pack:** `PackOpeningView` bật `SubmitDeckEditingStatus(true)` ngay tại `OnBeforeShow()` và duy trì khóa xuyên suốt khi chuyển sang `DeckBuilderView` (`_isTransitioningToDeckBuilder`).
- Mở rộng `MultiplayerSyncRegressionTests.cs` lên **17/17 PASS**.

---

## 6. Tháng 12/2026 — Server-Authoritative Map, Node Secret, Defeat/Disconnect, Xác Thực Phòng & Sửa Lệch Sprite (`5b09967`)

### 6.1. Đồng bộ Node `Secret` (`Shop` & `Rest`)
- **Nguyên nhân:** `HandleSecretNodeSelection()` roll cục bộ trên Host sau khi đã gửi `BroadcastCurrentMapState()`, và `MapStateBroadcast` không mang kết quả roll.
- **Giải pháp:** Tách `MapManager.ResolveSecretOutcome()`, thêm trường `ResolvedRoomTypeCode` vào `MapStateBroadcast` (`0` = chưa ghi đè, `> 0` = `(RoomType)(code - 1)`). Host roll trước khi broadcast → Client giải mã `effectiveRoomType` để mở `PackOpeningView` (`Shop`) hoặc chạy `RestNodeCoroutine()` (`Rest`) đồng bộ với Host.

### 6.2. Sửa lỗi thông báo cũ bị kẹt trên Map khi qua node mới
- **Nguyên nhân:** Tắt `MapSelectionUI` làm Unity hủy coroutine `HideDialogRoutine(2.5f)` trước khi `_dialogGO` kịp tắt.
- **Giải pháp:** Thêm `HideMapDialog()` gọi trong `OnDisable()`, `SelectNodeAsHost()`, và `SetMapVisible(...)`.

### 6.3. Luồng Thất bại (Defeat) & Mất kết nối (Disconnect) kèm Popup 3 giây
- **Thất bại (`NetworkCombatBridge.TriggerDefeat`):** Khi toàn bộ người chơi trong snapshot có `CurrentHp <= 0` (hoặc `localPlayerEntity.OnDeath` khi offline), dừng `HostSession`, hiện dialog `"THẤT BẠI — TOÀN ĐỘI ĐÃ GỤC NGÃ"` đếm ngược 3 giây rồi Host gọi `LoadNetworkScene("Lobby_Viet")` (Client có fallback 7.0s nếu Host treo).
- **Mất kết nối (`NetworkConnectionManager.HandleClientDisconnected`):** Reset sạch trạng thái mạng/map/combat, gán `LobbyLaunchConfig.SetPendingPopup("MẤT KẾT NỐI", ..., 3f)`, nạp ngay `Lobby_Viet` và hiển thị popup 3 giây tại `LobbyNetworkController.ShowTransientNoticeDialog(...)`.

### 6.4. Xác thực hiện diện trong phòng (`IsInRoom`) & Sửa lỗi Client văng phòng sau Game Over
- **Xác thực `IsInRoom`:** Bổ sung `RoomPresenceBroadcast` (`ClientId`, `IsInRoom`), heartbeat `1.5s`, gửi `SubmitRoomPresence(false)` tức thì khi `Disconnect()` hoặc chuyển về `TitleScreen`/`MainMenu`, và tự loại Client ma quá `5.0s` (`PruneTimedOutRoomClients()`).
- **Sửa lỗi văng phòng sau Game Over:** Thêm guard `if (Instance != this) return;` ở đầu `NetworkConnectionManager.OnDestroy()` / `OnApplicationQuit()` và `NetworkActionDispatcher.OnDestroy()` để `[Network_Manager]` bản sao trong scene `Lobby_Viet` không ngắt kết nối phiên `DontDestroyOnLoad` đang sống.

### 6.5. Kiến trúc Server-Authoritative Map & Sửa lỗi Replay trên Client
- **Full Map Broadcast:** Thêm `GameplayMap.SerializeToPackedString()` / `DeserializeFromPackedString()` truyền qua `MapStateBroadcast.PackedMapData`; tách riêng `encounterRng` trong `MapGenerator.cs`; Client tuyệt đối không tự sinh map cục bộ mà giải mã qua `RebuildFromSyncedMap()`.
- **Sửa Client mất Map khi chơi lại:** Tách `MapSelectionUI.EnsureInitializedAndSubscribed()` gọi ngay đầu `InitializeMapForCombatScene()` (kể cả khi `MapSelectionUI` mặc định inactive trong scene) + cache `LatestMapState` trong `NetworkActionDispatcher` để replay ngay nếu broadcast đến sớm hơn 1 frame.
- **Reset sạch trạng thái trận cũ:** Thêm `NetworkConnectionManager.ResetAllCombatStateForFreshRun()` khi về `Lobby_Viet` (hủy/tạo mới `PlayerRunInventory`, reset `MapManager`, `MapSelectionUI`, `NetworkCombatBridge`, `NetworkActionDispatcher`, `CombatViewSystemBootstrapper`).
- **Tự đóng Map khi vào trận:** Bổ sung `|| _isMapOpen` vào `enteredNewCombatRoom` và thêm cơ chế tự đóng Map trong `NetworkCombatBridge.ValidateAndReconcileEnemies()` khi snapshot có quái đang sống.
- **Sơ đồ kiến trúc Archify:** Xuất sơ đồ HTML tương tác so sánh Luồng Cũ vs Luồng Mới tại `.archify/workflow-map-replay-sync-20261202-121100/map-replay-sync.html`.

### 6.6. Sửa lỗi Sprite Player bị giật lùi khỏi thanh máu khi đánh Elite
- **Nguyên nhân:** `NetworkCombatBridge` truyền tọa độ Root `localPlayerEntity.transform.localPosition` (`PartySlots[1] = (-3.0, -0.6, 0)`) vào `anim.SetBaseLocalPosition(...)` của Child `EntityVisualAnimator` (vốn có `localPosition = (0, 0, 0)`), khiến khi bị Elite đánh (`PlayHitReaction` → `KillTransformTweens`) sprite bị giật lùi thêm `(-3.0, -0.6)`.
- **Giải pháp:** Chỉ gọi `SetBaseLocalPosition` khi `anim.transform == localPlayerEntity.transform`; thêm cờ `_isPlayingHitTween` và kiểm tra `!DOTween.IsTweening(transform)` trước khi lưu `_initialLocalPosition` trong `EntityVisualAnimator.cs`.

---

## 7. Tổng Hợp Bộ Kiểm Thử Tự Động Do GemVii Xây Dựng

### 7.1. Bộ Kiểm thử Nền tảng (`NetworkValidationAndDeckTests.cs` — 24–25 Testcases)
- Kiểm chứng `HostCombatSession`, `ActionValidator` (cooldown, sở hữu lá bài, spam action), `ServerCombatEngine`, đồng bộ đội hình 4 người, `RemotePlayerCombatVisual`, Boss AOE, và tuần tự hóa nhị phân FishNet `IBroadcast`.

### 7.2. Bộ Kiểm thử Hồi quy Đồng bộ Multiplayer (`MultiplayerSyncRegressionTests.cs` — 28/28 PASS)

| STT | Tên Testcase | Mục tiêu kiểm chứng |
|---:|---|---|
| 1 | `Client Receives Initial 5-Card Hand From Snapshot` | Client nhận đủ 5 lá bài khởi đầu từ Snapshot |
| 2 | `Empty Uninitialized Snapshot Does Not Wipe Client Hand` | Snapshot rỗng tạm thời không xóa tay bài Client |
| 3 | `Player Names Identical Across Host & Client Views` | Tên người chơi đồng nhất trên cả Host và Client |
| 4 | `ParrelSync Clone PlayerPrefs Isolation` | Cô lập khóa lưu tên giữa Main Editor và Clone |
| 5 | `Client Map Close Clears UIViewManager.HasActiveScreen` | Đóng Map giải phóng cờ màn hình đang mở |
| 6 | `Client Custom Deck Resolves Authoritatively On Host` | Bộ bài tùy chỉnh của Client được Host nhận đúng |
| 7 | `Broadcast Binary Roundtrip Preserves Names, Cards & Enemies` | Tuần tự hóa nhị phân FishNet bảo toàn dữ liệu |
| 8 | `Hidden MapSelectionUI Still Receives Host Reopen Broadcast` | Map đang ẩn vẫn nhận được lệnh mở lại từ Host |
| 9 | `Shield Syncs Identically On Local & Remote Visuals` | Khiên đồng bộ chính xác trên cả local & remote |
| 10 | `Client PackOpening Not Covered By Host Map Broadcast` | Broadcast Map không che mất màn hình mở Pack của Client |
| 11 | `CardPlayed Broadcast Triggers Remote Cast Animation For Shield & Heal` | Mọi lá bài (khiên/hồi máu) đều phát animation cho đồng đội |
| 12 | `Host Editing Deck Keeps Map Open For Clients` | Host chỉnh deck không làm mất Map phía Client |
| 13 | `Client PackOpening Survives Stray Closed-Map Broadcast After Combat` | Gói đóng Map sót lại không tắt nhầm PackOpeningView |
| 14 | `Host Timeout In Background Auto-Advances Without Hanging` | Hết 30s chạy nền Host tự chọn node, chống treo game |
| 15 | `Host Cooldown Does Not Double-Tick And Resets After Boss Rush` | Host không tick cooldown 2x và reset sạch sau Boss Rush |
| 16 | `Client Shop Node Opens PackOpeningView` | Client vào node `Shop` mở được `PackOpeningView` |
| 17 | `PackOpeningView Locks Node Transition Immediately And Across DeckBuilder` | Khóa chuyển node ngay khi mở Pack và xuyên suốt sang DeckBuilder |
| 18 | `Client Secret Node Rolled Shop Opens PackOpeningView` | Node `Secret` roll ra `Shop` mở Pack đồng bộ cho Client |
| 19 | `All Players Dead In Snapshot Triggers Defeat Dialog` | Toàn đội 0 HP kích hoạt hộp thoại `THẤT BẠI` |
| 20 | `Client Disconnect During Combat Sets Pending Lobby Popup And Resets State` | Mất kết nối giữa trận đặt popup `MẤT KẾT NỐI` 3s và reset mạng |
| 21 | `Room Presence False Removes Client From Host Room And Updates Count` | Client báo `IsInRoom = false` lập tức rời khỏi phòng Host |
| 22 | `Room Presence Timeout Evicts Ghost Client From Host Room` | Quá 5s không có heartbeat Host tự loại bỏ Client ma |
| 23 | `Duplicate NetworkConnectionManager Destroy Does Not Disconnect Live Session` | Hủy `[Network_Manager]` bản sao trong Lobby không ngắt phiên sống |
| 24 | `Server Broadcast Map Data Syncs Identical Map To Host And Client` | `PackedMapData` qua FishNet roundtrip dựng bản đồ giống 100% |
| 25 | `New WaveCombat Match After Reset Syncs Fresh Server Map` | Trận `WaveCombat` mới sau reset đồng bộ đúng bản đồ mới từ Server |
| 26 | `Inactive Client MapSelectionUI Still Receives Server Map On Replay` | `MapSelectionUI` inactive khi chơi lại vẫn nhận & mở Map từ Server |
| 27 | `Client Map Auto-Closes When Host Enters First Node Or Combat Enemies Spawn` | Map Client tự đóng khi Host vào node đầu hoặc quái xuất hiện |
| 28 | `Child VisualAnimator Does Not Drift From HealthBar On Slot Assign And Hit` | Child `EntityVisualAnimator` không bị giật lùi khỏi thanh máu khi dính đòn |

---

## 8. Danh Mục Tệp Mã Nguồn Trọng Tâm Do GemVii Xây Dựng & Bảo Trì

| Nhóm chức năng | Các tệp mã nguồn chính |
|---|---|
| **Authoritative Server & Validation** | `HostCombatSession.cs`, `ServerCombatEngine.cs`, `PlayerSessionState.cs`, `BossSessionState.cs`, `ActionValidator.cs`, `ValidationResult.cs` |
| **FishNet Transport & Broadcasts** | `NetworkConnectionManager.cs`, `NetworkActionDispatcher.cs`, `NetworkCombatBridge.cs`, `NetworkHUD.cs`, `Shared/Contracts/*`, `Shared/DTOs/*` |
| **Lobby, Settings & Dark Fantasy UI** | `LobbyNetworkController.cs`, `GameSettingsManager.cs`, `InGameSettingsController.cs`, `DarkFantasyGuiTheme.cs` |
| **Wave Combat, Boss & Remote Visuals** | `EnemyWaveManager.cs`, `EnemyCombatEntity.cs`, `RemotePlayerCombatVisual.cs`, `EntityVisualAnimator.cs`, `PlayerDeckController.cs` |
| **Server-Authoritative Map Sync** | `GameplayMap.cs`, `MapGenerator.cs`, `MapManager.cs`, `MapSelectionUI.cs`, `CombatViewSystemBootstrapper.cs` |
| **Kiểm thử tự động & Tài liệu** | `NetworkValidationAndDeckTests.cs`, `MultiplayerSyncRegressionTests.cs`, `Docs/BaoCao_DoAnTotNghiep_HCMUT/` |
