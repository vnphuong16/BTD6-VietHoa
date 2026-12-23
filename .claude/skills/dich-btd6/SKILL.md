---
name: dich-btd6
description: Dịch tiếp, sửa bản dịch, rà soát thuật ngữ, build bộ cài và phát hành bản Việt hóa Bloons TD 6. Dùng khi game cập nhật, khi cần dịch câu mới, sửa câu cũ, sửa font, hoặc ra release mới.
---

# Việt hóa Bloons TD 6

Trả lời người dùng bằng tiếng Việt. Chạy lệnh ở thư mục gốc repo, trong PowerShell 5.1.

## Nguyên tắc

- Đọc `GLOSSARY.md` trước khi dịch. Thuật ngữ mới thì thêm vào đó.
- Không tự mở game, không tự cài vào game khi người dùng chưa bảo.
- Không commit dữ liệu gốc của game (`backup/`, `extracted/`, `translate/en/`), `.gitignore` đã chặn.
- Commit, PR, README, release không ghi tên hay dòng attribution của công cụ AI.
- Commit bằng email noreply của GitHub, không để lộ email thật.

## Máy mới (vừa clone)

Cần game đã cài qua Steam, Inno Setup 6, và `gh` nếu muốn phát hành.

```powershell
.\build.ps1 -ToolsOnly
.\tools\btd6.ps1 extract     # game ở chỗ khác: thêm -Game "đường dẫn"
```

Sau đó **so phiên bản game với bảng trong README.md**:

- Cùng phiên bản: `.\tools\btd6.ps1 export`, rồi `check` phải ra `missing=0 placeholder_mismatch=0`.
- Game đã mới hơn: làm theo mục "Game cập nhật". Tuyệt đối không build ngay.

## Game cập nhật

Mã `E00001`, `F00001` đánh theo **thứ tự câu**, nên bản mới sẽ lệch mã. `translate/ids.tsv` giữ `mã, id trong game, dấu vân tay câu tiếng Anh` để ghép lại.

1. Working tree phải sạch (đã commit), vì `remap` ghi đè `translate/vi`.
2. Để Steam cập nhật xong. Nếu thư mục game còn `_viethoa\backup` từ phiên bản cũ, `extract` sẽ lấy nhầm bản cũ: nhờ người dùng gỡ bản Việt hóa rồi *Verify integrity of game files* trước.
3. `.\tools\btd6.ps1 extract`
4. `.\tools\btd6.ps1 remap` chạy **đúng một lần**. Kết quả nằm ở `work\todo.tsv`, cột: `MOI|DOI, mã, id, tiếng Anh, bản dịch cũ`. File này không lên git, đừng xóa trước khi dịch xong.
5. Dịch các dòng `MOI`, xem lại các dòng `DOI`, ghi vào `translate/vi/partNN.tsv` theo dạng `mã<TAB>nội dung` (mã nằm ở part nào thì xem file cùng tên trong `translate/en`).
6. `check`, rồi `review` (mất vài phút, nên chạy nền) và đọc `work\review.txt`.
7. Mở `fonts/fonts.txt`: nếu build báo `CANH BAO` thiếu font thì pathId đã đổi, tìm lại bằng `.\bin\UnityBundle.exe fonts <bundle>`.
8. Cập nhật phiên bản trong README và `AppVersion` trong `installer/BTD6_VietHoa.iss`.

## Quy tắc dịch

- Giọng vui nhộn, ngắn gọn, xưng "bạn". Chữ trên nút phải ngắn.
- Giữ nguyên: mã đầu dòng, `{0}`, thẻ `<...>`, `[Island Slot]` và các thẻ `[... Slot]`, `\n`. Lệch mã thì câu đó tự quay về tiếng Anh.
- Một tên chỉ có một cách dịch ở mọi chỗ: tên tháp, nâng cấp, bản đồ, vật phẩm được nhắc trong mô tả phải khớp tên gốc.
- Cùng chữ tiếng Anh nhưng khác ngữ cảnh thì được dịch khác. Ví dụ "Close" là "Đóng" (nút) và "Gần Nhất" (chế độ nhắm).
- Chữ viết hoa toàn bộ thì bản dịch cũng viết hoa toàn bộ.

## Build và phát hành

```powershell
.\build.ps1
```

Ra `dist\BTD6_VietHoa_Setup.exe` và `.sha256`. Build phải báo `fallback_placeholder=0`. Chỉ phát hành khi người dùng yêu cầu:

```powershell
gh release create vX.Y dist\BTD6_VietHoa_Setup.exe dist\BTD6_VietHoa_Setup.exe.sha256 --title "vX.Y – Bloons TD 6 <phiên bản>" --notes-file <file ghi chú có SHA-256>
```

## Kiến thức kỹ thuật

- Chữ nằm trong TextAsset `English` và `FrontierEnglish` của `localization_assets_all_*.bundle`, có hai bản Full và Half, phải sửa cả hai.
- Game kiểm tra CRC của bundle qua `aa\catalog.bin`. Không tắt (`UnityBundle nocrc`) thì game crash khi mở: "The scene is invalid". Bộ cài đã tự làm.
- Font là TMP SDF nằm cùng bundle. `FontGen.cs` dựng lại 4 font Latin từ Segoe UI, atlas 1024×1024. Font gốc thiếu dấu tiếng Việt.
- File `.ps1` và `.iss` có tiếng Việt phải lưu UTF-8 **có BOM**; TSV là UTF-8 **không BOM**.

Prompt mẫu cho người dùng: [prompts.md](prompts.md).
