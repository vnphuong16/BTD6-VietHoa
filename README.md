# Bloons TD 6 – Việt hóa

Bản dịch tiếng Việt cho **Bloons TD 6** (Steam, Windows): đủ 13.536 câu, gồm cả phần Rogue Legends và Frontier, kèm font hiển thị đủ dấu.

| Bản Việt hóa | Phiên bản game | Steam build |
|---|---|---|
| v1.0 | 58.2 | 27219645 |

## Cài đặt

1. Tải `BTD6_VietHoa_Setup.exe` ở mục **Releases**.
2. **Tắt game**, chạy bộ cài. Thư mục mặc định là thư mục Steam, có thể chọn lại.
3. Mở game, để ngôn ngữ **English** là thấy tiếng Việt.

Bộ cài chưa có chữ ký số nên Windows SmartScreen có thể cảnh báo. Kiểm tra file tải về bằng SHA-256 ghi trong trang release:

```powershell
Get-FileHash .\BTD6_VietHoa_Setup.exe -Algorithm SHA256
```

**Gỡ:** Settings > Apps > Installed apps > "Bloons TD 6 - Việt Hóa". File gốc đã sao lưu trong `<game>\_viethoa\backup` sẽ được trả lại.

**Khi Steam cập nhật game:** nên chờ bản Việt hóa ứng với phiên bản mới. Nếu game lỗi, gỡ bản Việt hóa rồi dùng *Verify integrity of game files* trên Steam.

## Bộ cài thay đổi gì

- Ghi bản dịch vào hai file ngôn ngữ `localization_assets_all_*.bundle` (Full và Half).
- Dựng lại 4 font chữ Latin từ Segoe UI có sẵn trên máy người cài. Bộ cài không kèm file font.
- Tắt kiểm tra CRC của riêng file ngôn ngữ trong `catalog.bin`; thiếu bước này game sẽ crash khi mở.

## Cấu trúc

| Đường dẫn | Nội dung |
|---|---|
| `translate/vi/` | Bản dịch, mỗi dòng `mã<TAB>nội dung` |
| `translate/ids.tsv` | Chỉ mục câu, dùng để ghép bản dịch khi game cập nhật |
| `GLOSSARY.md` | Bảng thuật ngữ |
| `fonts/fonts.txt` | Font thay thế và cỡ chữ |
| `tools/` | Công cụ đọc/ghi bundle Unity, dựng font, rà soát |
| `installer/` | Kịch bản Inno Setup |
| `build.ps1` | Build toàn bộ |

Dữ liệu gốc và chữ tiếng Anh của game không nằm trong repo; các lệnh dưới đây lấy từ bản game trên máy bạn.

## Tự build

Cần Windows, game đã cài và [Inno Setup 6](https://jrsoftware.org/isdl.php).

```powershell
.\build.ps1 -ToolsOnly        # biên dịch công cụ
.\tools\btd6.ps1 extract      # lấy dữ liệu gốc từ game (game ở chỗ khác: thêm -Game "đường dẫn")
.\tools\btd6.ps1 export       # xuất chữ tiếng Anh ra translate\en để đối chiếu
.\build.ps1                   # kiểm tra, build, đóng gói vào dist\ kèm SHA-256
```

Khi sửa bản dịch, giữ nguyên mã đầu dòng, `{0}`, thẻ `<...>` và thẻ như `[Island Slot]`. Câu nào lệch các mã này sẽ tự quay về tiếng Anh.

Mã `E00001`, `F00001`... đánh theo thứ tự câu trong file game, nên game cập nhật sẽ làm lệch mã. Khi đó chạy `extract` rồi `.\tools\btd6.ps1 remap` (một lần) để ghép lại bản dịch cũ; câu mới và câu bị đổi nằm trong `work\todo.tsv`.

## Lưu ý

Dự án của người hâm mộ, không liên quan đến Ninja Kiwi. Bloons TD 6 và nội dung game thuộc về Ninja Kiwi. Bản này sửa file game, bạn tự chịu trách nhiệm khi sử dụng.
