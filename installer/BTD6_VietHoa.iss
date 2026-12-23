; Bộ cài Việt hóa Bloons TD 6
; Biên dịch: ISCC.exe BTD6_VietHoa.iss
; - Chọn thư mục game (mặc định thư mục Steam trên ổ C).
; - Bộ cài sao lưu 2 file localization_assets_all_*.bundle (Full, Half) vào _viethoa\backup
;   rồi ghi bản dịch (English.xml, FrontierEnglish.xml) vào bundle bằng UnityBundle.exe.
; - Gỡ cài đặt chép bản sao lưu trở lại.

#define AppName "Bloons TD 6 - Việt Hóa"
#define AppVersion "1.0"
#define Src ".."
#define AA "BloonsTD6_Data\StreamingAssets\aa\StandaloneWindows64"

[Setup]
AppId=BTD6VietHoa
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=BTD6 VietHoa
DefaultDirName={code:GetGameDir}
AppendDefaultDirName=no
DirExistsWarning=no
UsePreviousAppDir=no
DisableProgramGroupPage=yes
DisableDirPage=no
CreateUninstallRegKey=yes
UninstallFilesDir={app}\_viethoa
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UsedUserAreasWarning=no
OutputDir={#Src}\dist
OutputBaseFilename=BTD6_VietHoa_Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#AppName}

[Messages]
WelcomeLabel1=Chào mừng đến với bộ cài [name]
WelcomeLabel2=Bộ cài sẽ ghi bản Việt hóa vào dữ liệu ngôn ngữ của Bloons TD 6.%n%nBản gốc được sao lưu, gỡ cài đặt sẽ trả game về nguyên trạng.%n%nHãy TẮT GAME trước khi tiếp tục.
SelectDirDesc=Chọn thư mục cài game Bloons TD 6.
SelectDirLabel3=Chọn thư mục game (thư mục có file BloonsTD6.exe). Mặc định là thư mục Steam trên ổ C.
SelectDirBrowseLabel=Bấm Tiếp để tiếp tục. Nếu game cài ở chỗ khác, bấm Chọn... để tìm.
FinishedHeadingLabel=Đã cài xong [name]
FinishedLabelNoIcons=Mở game, để ngôn ngữ English trong Cài đặt để hiển thị tiếng Việt.%n%nMuốn gỡ: vào Settings > Apps > Installed apps, tìm "[name]".%nLưu ý: khi game cập nhật qua Steam, cần chạy lại bộ cài.
ButtonNext=&Tiếp >
ButtonBack=< &Lùi
ButtonInstall=&Cài đặt
ButtonFinish=&Xong
ButtonCancel=Hủy
ButtonBrowse=&Chọn...

[Files]
Source: "{#Src}\bin\UnityBundle.exe"; DestDir: "{app}\_viethoa"; Flags: ignoreversion
Source: "{#Src}\bin\commonstrings.txt"; DestDir: "{app}\_viethoa"; Flags: ignoreversion
Source: "{#Src}\output\English.xml"; DestDir: "{app}\_viethoa"; Flags: ignoreversion
Source: "{#Src}\output\FrontierEnglish.xml"; DestDir: "{app}\_viethoa"; Flags: ignoreversion

[UninstallDelete]
Type: filesandordirs; Name: "{app}\_viethoa\backup"
Type: dirifempty; Name: "{app}\_viethoa"

[Code]
function GetGameDir(Param: String): String;
var SteamPath: String;
begin
  Result := ExpandConstant('{commonpf32}\Steam\steamapps\common\BloonsTD6');
  if RegQueryStringValue(HKCU, 'Software\Valve\Steam', 'SteamPath', SteamPath) then
  begin
    StringChangeEx(SteamPath, '/', '\', True);
    if FileExists(SteamPath + '\steamapps\common\BloonsTD6\BloonsTD6.exe') then
      Result := SteamPath + '\steamapps\common\BloonsTD6';
  end;
end;

function FindBundle(Dir: String): String;
var FR: TFindRec;
begin
  Result := '';
  if FindFirst(AddBackslash(Dir) + 'localization_assets_all_*.bundle', FR) then
  begin
    Result := FR.Name;
    FindClose(FR);
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectDir) and
     ((not FileExists(AddBackslash(WizardDirValue) + 'BloonsTD6.exe')) or
      (FindBundle(AddBackslash(WizardDirValue) + '{#AA}\Full') = '')) then
  begin
    MsgBox('Không tìm thấy BloonsTD6.exe hoặc dữ liệu ngôn ngữ trong thư mục đã chọn.' + #13#10 +
           'Hãy chọn đúng thư mục cài Bloons TD 6.', mbError, MB_OK);
    Result := False;
  end;
end;

{ Font tiếng Việt: dựng từ Segoe UI có sẵn trong Windows (không đóng gói font vào bộ cài) }
function FontArgs(): String;
var Black, Semi: String;
begin
  Result := '';
  Black := ExpandConstant('{fonts}\seguibl.ttf');
  Semi := ExpandConstant('{fonts}\seguisb.ttf');
  if FileExists(Black) then
    Result := Result + ' "font:-1018869954751217036=' + Black + '|35" "font:-8655491429519840740=' + Black + '|36"';
  if FileExists(Semi) then
    Result := Result + ' "font:853103197233420277=' + Semi + '|35" "font:5802095058454896196=' + Semi + '|35"';
end;

procedure PatchOne(Q: String);
var Rc: Integer; App, Dir, Name, Bak, VH: String;
begin
  App := ExpandConstant('{app}');
  VH := App + '\_viethoa';
  Dir := App + '\{#AA}\' + Q;
  Name := FindBundle(Dir);
  if Name = '' then Exit;
  Bak := VH + '\backup\' + Q + '\' + Name;
  ForceDirectories(VH + '\backup\' + Q);
  { Chỉ sao lưu khi chưa có (chạy lại bộ cài không ghi đè bản gốc bằng bản đã vá) }
  if not FileExists(Bak) then
    if not FileCopy(Dir + '\' + Name, Bak, False) then
    begin
      MsgBox('Không sao lưu được ' + Q + '\' + Name + '.', mbError, MB_OK);
      Exit;
    end;
  if not Exec(VH + '\UnityBundle.exe',
      'replace "' + Bak + '" "' + Dir + '\' + Name + '" "English=' + VH + '\English.xml" "FrontierEnglish=' + VH + '\FrontierEnglish.xml"' + FontArgs(),
      '', SW_HIDE, ewWaitUntilTerminated, Rc) or (Rc <> 0) then
    MsgBox('Ghi bản Việt hóa (' + Q + ') THẤT BẠI (mã ' + IntToStr(Rc) + ').' + #13#10 +
           'Hãy tắt game rồi chạy lại bộ cài.', mbError, MB_OK);
end;

{ Game kiểm tra CRC của bundle qua catalog.bin: tắt CRC cho bundle ngôn ngữ }
procedure PatchCatalog();
var Rc, Sz: Integer; App, VH, Cat, Bak, Name: String;
begin
  App := ExpandConstant('{app}');
  VH := App + '\_viethoa';
  Cat := App + '\BloonsTD6_Data\StreamingAssets\aa\catalog.bin';
  Bak := VH + '\backup\catalog.bin';
  Name := FindBundle(VH + '\backup\Full');
  if (Name = '') or not FileSize(VH + '\backup\Full\' + Name, Sz) then Exit;
  if not FileExists(Bak) then
    if not FileCopy(Cat, Bak, False) then
    begin
      MsgBox('Không sao lưu được catalog.bin.', mbError, MB_OK);
      Exit;
    end;
  if not Exec(VH + '\UnityBundle.exe', 'nocrc "' + Cat + '" "' + Name + '" ' + IntToStr(Sz),
      '', SW_HIDE, ewWaitUntilTerminated, Rc) or (Rc <> 0) then
    MsgBox('Sửa catalog.bin THẤT BẠI (mã ' + IntToStr(Rc) + '). Game có thể không mở được;' + #13#10 +
           'hãy gỡ bản Việt hóa hoặc dùng "Verify integrity of game files" trên Steam.', mbError, MB_OK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    PatchOne('Full');
    PatchOne('Half');
    PatchCatalog();
  end;
end;

procedure RestoreOne(Q: String);
var App, Dir, BakDir, Name: String;
begin
  App := ExpandConstant('{app}');
  Dir := App + '\{#AA}\' + Q;
  BakDir := App + '\_viethoa\backup\' + Q;
  Name := FindBundle(BakDir);
  if Name = '' then Exit;
  if not FileCopy(BakDir + '\' + Name, Dir + '\' + Name, False) then
    MsgBox('Không khôi phục được ' + Q + '\' + Name + '. Hãy tắt game rồi gỡ lại,' + #13#10 +
           'hoặc dùng "Verify integrity of game files" trên Steam.', mbError, MB_OK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    RestoreOne('Full');
    RestoreOne('Half');
    if FileExists(ExpandConstant('{app}\_viethoa\backup\catalog.bin')) then
      FileCopy(ExpandConstant('{app}\_viethoa\backup\catalog.bin'),
               ExpandConstant('{app}\BloonsTD6_Data\StreamingAssets\aa\catalog.bin'), False);
  end;
end;
