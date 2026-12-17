// Thử DLL menu File Explorer (src/TsuFiles.ExplorerMenu, C) dưới AddressSanitizer: DLL chạy trong explorer.exe nên lỗi bộ nhớ ở đó
// làm sập Explorer. Dịch và chạy bằng build/test-explorer-menu-asan.ps1 (CI: ci.yml, job build-core).
//
// Tệp nguồn của DLL được gộp thẳng vào đây; các hàm hệ thống chạm tới máy thật (thư mục dữ liệu, thư mục tạm, mở tiến trình)
// được thay bằng hàm giả, nên lượt thử không đọc cài đặt của người dùng và không mở TsuFiles.exe. Cấp phát đi qua hàm đếm để
// bắt rò rỉ (AddressSanitizer trên Windows không có LeakSanitizer) và để thử nhánh hết bộ nhớ.

#define WIN32_LEAN_AND_MEAN
#define COBJMACROS
#define CINTERFACE
#include <windows.h>
#include <shobjidl.h>
#include <shellapi.h>
#include <shlobj.h>
#include <shlwapi.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static void CleanupTemp(void); // xoá thư mục tạm của lượt thử, kể cả khi một CHECK hỏng

#define CHECK(condition)                                                                                               \
    do                                                                                                                 \
    {                                                                                                                  \
        if (!(condition))                                                                                              \
        {                                                                                                              \
            CleanupTemp();                                                                                             \
            fprintf(stderr, "HONG dong %d: %s\n", __LINE__, #condition);                                               \
            exit(1);                                                                                                   \
        }                                                                                                              \
    } while (0)

// ---- Hàm giả ---------------------------------------------------------------------------------------------------

static WCHAR t_root[MAX_PATH];    // thư mục tạm của lượt thử, kết thúc bằng '\'
static const WCHAR *t_dataFolder; // NULL = hỏi thư mục dữ liệu thất bại
static const WCHAR *t_module;     // đường dẫn DLL giả
static LONG t_live;               // số khối bộ nhớ chưa trả
static int t_failAfter = -1;      // >= 0: lần cấp phát thứ n trở đi thất bại
static BOOL t_processOk = TRUE;
static int t_started;
static WCHAR *t_commandLine;

static BOOL AllocationFails(void)
{
    if (t_failAfter < 0)
        return FALSE;
    if (t_failAfter == 0)
        return TRUE;
    t_failAfter--;
    return FALSE;
}

static LPVOID Test_HeapAlloc(HANDLE heap, DWORD flags, SIZE_T size)
{
    LPVOID block = AllocationFails() ? NULL : HeapAlloc(heap, flags, size);
    if (block)
        t_live++;
    return block;
}

static LPVOID Test_HeapReAlloc(HANDLE heap, DWORD flags, LPVOID block, SIZE_T size)
{
    return AllocationFails() ? NULL : HeapReAlloc(heap, flags, block, size);
}

static BOOL Test_HeapFree(HANDLE heap, DWORD flags, LPVOID block)
{
    if (block)
        t_live--;
    return HeapFree(heap, flags, block);
}

static HRESULT Test_SHGetKnownFolderPath(const KNOWNFOLDERID *id, DWORD flags, HANDLE token, PWSTR *path)
{
    (void)id;
    (void)flags;
    (void)token;
    *path = NULL;
    return t_dataFolder ? SHStrDupW(t_dataFolder, path) : E_FAIL;
}

static DWORD Test_GetModuleFileNameW(HMODULE module, LPWSTR buffer, DWORD size)
{
    (void)module;
    DWORD length = (DWORD)lstrlenW(t_module);
    if (length >= size)
    {
        // Như Windows: cắt cho vừa, kết thúc bằng 0, trả về size.
        memcpy(buffer, t_module, (size - 1) * sizeof(WCHAR));
        buffer[size - 1] = 0;
        return size;
    }
    memcpy(buffer, t_module, (length + 1) * sizeof(WCHAR));
    return length;
}

static DWORD Test_GetTempPathW(DWORD size, LPWSTR buffer)
{
    DWORD length = (DWORD)lstrlenW(t_root);
    if (length >= size)
        return length + 1;
    memcpy(buffer, t_root, (length + 1) * sizeof(WCHAR));
    return length;
}

static BOOL Test_CreateProcessW(LPCWSTR exe, LPWSTR commandLine, LPSECURITY_ATTRIBUTES process, LPSECURITY_ATTRIBUTES thread,
                                BOOL inherit, DWORD flags, LPVOID environment, LPCWSTR folder, LPSTARTUPINFOW startup,
                                LPPROCESS_INFORMATION information)
{
    (void)process;
    (void)thread;
    (void)environment;
    (void)information;
    CHECK(!inherit && flags == 0 && startup->cb == sizeof(STARTUPINFOW));
    CHECK(lstrlenW(exe) > 0 && lstrlenW(folder) > 0 && folder[lstrlenW(folder) - 1] == L'\\');
    CHECK(lstrlenW(commandLine) < 32767);
    free(t_commandLine);
    t_commandLine = _wcsdup(commandLine);
    CHECK(t_commandLine);
    t_started++;
    if (!t_processOk)
        SetLastError(ERROR_FILE_NOT_FOUND);
    return t_processOk; // handle trong information giữ NULL: CloseHandle(NULL) chỉ trả FALSE
}

static BOOL Test_AllowSetForegroundWindow(DWORD process)
{
    (void)process;
    return TRUE;
}

#define HeapAlloc Test_HeapAlloc
#define HeapReAlloc Test_HeapReAlloc
#define HeapFree Test_HeapFree
#define SHGetKnownFolderPath Test_SHGetKnownFolderPath
#define GetModuleFileNameW Test_GetModuleFileNameW
#define GetTempPathW Test_GetTempPathW
#define CreateProcessW Test_CreateProcessW
#define AllowSetForegroundWindow Test_AllowSetForegroundWindow
#include "../../src/TsuFiles.ExplorerMenu/TsuFilesExplorerMenu.c"
#undef HeapAlloc
#undef HeapReAlloc
#undef HeapFree
#undef SHGetKnownFolderPath
#undef GetModuleFileNameW
#undef GetTempPathW
#undef CreateProcessW
#undef AllowSetForegroundWindow

// ---- Vùng chọn giả: số tệp và độ dài đường dẫn tuỳ ý, không cần tệp thật -----------------------------------------

typedef struct FakeItem
{
    IShellItem iface;
    LONG refs;
    WCHAR *path; // NULL = mục ảo không có đường dẫn
} FakeItem;

typedef struct FakeArray
{
    IShellItemArray iface;
    DWORD count;
    FakeItem *items;
    SFGAOF attributes;
    BOOL countFails;
} FakeArray;

static ULONG STDMETHODCALLTYPE FakeItem_AddRef(IShellItem *self)
{
    return (ULONG)++((FakeItem *)self)->refs;
}

static ULONG STDMETHODCALLTYPE FakeItem_Release(IShellItem *self)
{
    CHECK(((FakeItem *)self)->refs > 0);
    return (ULONG)--((FakeItem *)self)->refs;
}

static HRESULT STDMETHODCALLTYPE FakeItem_GetDisplayName(IShellItem *self, SIGDN kind, LPWSTR *name)
{
    CHECK(kind == SIGDN_FILESYSPATH);
    *name = NULL;
    WCHAR *path = ((FakeItem *)self)->path;
    return path ? SHStrDupW(path, name) : E_INVALIDARG;
}

static HRESULT STDMETHODCALLTYPE FakeArray_GetAttributes(IShellItemArray *self, SIATTRIBFLAGS flags, SFGAOF mask, SFGAOF *attributes)
{
    (void)flags;
    *attributes = ((FakeArray *)self)->attributes & mask;
    return *attributes == mask ? S_OK : S_FALSE;
}

static HRESULT STDMETHODCALLTYPE FakeArray_GetCount(IShellItemArray *self, DWORD *count)
{
    *count = ((FakeArray *)self)->count;
    return ((FakeArray *)self)->countFails ? E_FAIL : S_OK;
}

static HRESULT STDMETHODCALLTYPE FakeArray_GetItemAt(IShellItemArray *self, DWORD index, IShellItem **item)
{
    FakeArray *array = (FakeArray *)self;
    CHECK(index < array->count);
    *item = &array->items[index].iface;
    IShellItem_AddRef(*item);
    return S_OK;
}

static IShellItemVtbl t_itemVtbl;
static IShellItemArrayVtbl t_arrayVtbl;

static FakeArray *NewSelection(DWORD count, int pathLength)
{
    FakeArray *array = (FakeArray *)calloc(1, sizeof(FakeArray));
    CHECK(array);
    array->iface.lpVtbl = &t_arrayVtbl;
    array->attributes = SFGAO_FILESYSTEM | SFGAO_STREAM;
    array->count = count;
    array->items = (FakeItem *)calloc(count ? count : 1, sizeof(FakeItem));
    CHECK(array->items);
    for (DWORD i = 0; i < count; i++)
    {
        WCHAR *path = (WCHAR *)malloc(((SIZE_T)pathLength + 1) * sizeof(WCHAR));
        CHECK(path);
        for (int c = 0; c < pathLength; c++)
            path[c] = (WCHAR)(c % 7 == 3 ? 0x1EC7 : L'a' + (i + (DWORD)c) % 26); // có chữ Việt: 3 byte UTF-8
        path[pathLength] = 0;
        array->items[i].iface.lpVtbl = &t_itemVtbl;
        array->items[i].path = path;
    }
    return array;
}

static void FreeSelection(FakeArray *array)
{
    for (DWORD i = 0; i < array->count; i++)
    {
        CHECK(array->items[i].refs == 0);
        free(array->items[i].path);
    }
    free(array->items);
    free(array);
}

// ---- Các ca thử ------------------------------------------------------------------------------------------------

static WCHAR t_data[MAX_PATH];
static WCHAR t_titleFile[MAX_PATH * 2];

static void WriteTitle(const void *bytes, DWORD size)
{
    HANDLE file = CreateFileW(t_titleFile, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    CHECK(file != INVALID_HANDLE_VALUE);
    DWORD done = 0;
    CHECK(WriteFile(file, bytes, size, &done, NULL) && done == size);
    CloseHandle(file);
}

static void CheckTitle(IExplorerCommand *command, const void *bytes, DWORD size, const WCHAR *expected)
{
    WriteTitle(bytes, size);
    LPWSTR title = NULL;
    CHECK(IExplorerCommand_GetTitle(command, NULL, &title) == S_OK && title);
    CHECK(lstrlenW(title) < 128);
    if (expected)
        CHECK(lstrcmpW(title, expected) == 0);
    CoTaskMemFree(title);
}

static void TestTitles(IExplorerCommand *command)
{
    CheckTitle(command, "Convert", 7, L"Convert");
    CheckTitle(command, "\xEF\xBB\xBF" "Convert \t\r\nhai", 15, L"Convert");
    CheckTitle(command, "\xEF\xBB\xBF", 3, DEFAULT_TITLE);
    CheckTitle(command, "\xEF\xBB", 2, DEFAULT_TITLE);
    CheckTitle(command, "", 0, DEFAULT_TITLE);
    CheckTitle(command, "\r\n", 2, DEFAULT_TITLE);
    CheckTitle(command, "   \t ", 5, DEFAULT_TITLE);
    CheckTitle(command, "a\xFF\xFE", 3, DEFAULT_TITLE);

    // Quanh hai giới hạn: 127 chữ của vùng tiêu đề và 511 byte của vùng đọc.
    char bytes[1024];
    memset(bytes, 'x', sizeof(bytes));
    for (DWORD size = 120; size <= 135; size++)
        CheckTitle(command, bytes, size, size <= 127 ? NULL : DEFAULT_TITLE);
    for (DWORD size = 505; size <= 520; size++)
        CheckTitle(command, bytes, size, DEFAULT_TITLE);
    bytes[10] = '\n';
    CheckTitle(command, bytes, sizeof(bytes), L"xxxxxxxxxx");

    // Nội dung bất kỳ (seed cố định để lỗi lặp lại được).
    unsigned int random = 20261217;
    for (int round = 0; round < 3000; round++)
    {
        random = random * 1103515245u + 12345u;
        DWORD size = (random >> 8) % 600;
        for (DWORD i = 0; i < size; i++)
        {
            random = random * 1103515245u + 12345u;
            BYTE value = (BYTE)(random >> 16);
            bytes[i] = (char)(round % 3 == 0 ? value : round % 3 == 1 ? value % 96 + 32 : "\xE1\xBB\x83 \t\r\n"[value % 7]);
        }
        CheckTitle(command, bytes, size, NULL);
    }
}

static int StateOf(IExplorerCommand *command, IShellItemArray *items)
{
    EXPCMDSTATE state = 0x55;
    CHECK(IExplorerCommand_GetState(command, items, FALSE, &state) == S_OK);
    return (int)state;
}

static void TestState(IExplorerCommand *command)
{
    WriteTitle("Convert", 7);
    FakeArray *selection = NewSelection(1, 20);
    CHECK(StateOf(command, &selection->iface) == (int)ECS_ENABLED);
    selection->attributes = SFGAO_FILESYSTEM;
    CHECK(StateOf(command, &selection->iface) == (int)ECS_HIDDEN);
    CHECK(StateOf(command, NULL) == (int)ECS_HIDDEN);
    FreeSelection(selection);

    // Vùng chọn thật của shell: tệp thì hiện, thư mục thì ẩn.
    for (int folder = 0; folder < 2; folder++)
    {
        IShellItem *item = NULL;
        IShellItemArray *items = NULL;
        CHECK(SUCCEEDED(SHCreateItemFromParsingName(folder ? t_data : t_titleFile, NULL, &IID_IShellItem, (void **)&item)));
        CHECK(SUCCEEDED(SHCreateShellItemArrayFromShellItem(item, &IID_IShellItemArray, (void **)&items)));
        CHECK(StateOf(command, items) == (folder ? (int)ECS_HIDDEN : (int)ECS_ENABLED));
        IShellItemArray_Release(items);
        IShellItem_Release(item);
    }

    // Không có tệp tiêu đề, không hỏi được thư mục dữ liệu, thư mục dài quá vùng đệm 1024 chữ.
    CHECK(DeleteFileW(t_titleFile));
    CHECK(StateOf(command, NULL) == (int)ECS_HIDDEN);
    t_dataFolder = NULL;
    CHECK(StateOf(command, NULL) == (int)ECS_HIDDEN);
    static WCHAR longFolder[1101];
    for (int length = 980; length < 1100; length++)
    {
        for (int i = 0; i < length; i++)
            longFolder[i] = L'd';
        longFolder[length] = 0;
        t_dataFolder = longFolder;
        CHECK(StateOf(command, NULL) == (int)ECS_HIDDEN);
    }
    t_dataFolder = t_data;
}

static void TestModulePaths(IExplorerCommand *command)
{
    const WCHAR *normal = t_module;
    static WCHAR path[1101];
    for (int length = 1; length < 1100; length++)
    {
        for (int i = 0; i < length; i++)
            path[i] = L'm';
        path[length] = 0;
        if (length > 12)
            path[length - 12] = L'\\';
        t_module = path;
        LPWSTR icon = NULL;
        HRESULT hr = IExplorerCommand_GetIcon(command, NULL, &icon);
        // Thư mục (length - 11 chữ) + "TsuFiles.exe,0" (14 chữ) + số 0 phải vừa 1024 chữ.
        CHECK(SUCCEEDED(hr) == (length > 12 && length < 1024 && length - 11 + 14 < 1024));
        CHECK(SUCCEEDED(hr) == (icon != NULL));
        CoTaskMemFree(icon);

        // Dòng lệnh từ thư mục cài rất sâu: cùng vùng đệm 1024 chữ ở StartApp.
        FakeArray *selection = NewSelection(1, 10);
        hr = IExplorerCommand_Invoke(command, &selection->iface, NULL);
        CHECK(SUCCEEDED(hr) == (length > 12 && length < 1024 && length - 11 + 12 < 1024));
        FreeSelection(selection);
    }
    t_module = normal;
}

/// Kích thước tệp danh sách trong dòng lệnh vừa mở rồi xoá tệp đó; -1 khi dòng lệnh không dùng danh sách.
static LONGLONG TakeListFile(void)
{
    const WCHAR option[] = L" --convert-list \"";
    const WCHAR *found = StrStrW(t_commandLine, option);
    if (!found)
        return -1;
    WCHAR path[MAX_PATH + 64];
    lstrcpynW(path, found + ARRAYSIZE(option) - 1, ARRAYSIZE(path));
    CHECK(path[lstrlenW(path) - 1] == L'"');
    path[lstrlenW(path) - 1] = 0;
    HANDLE file = CreateFileW(path, GENERIC_READ, 0, NULL, OPEN_EXISTING, 0, NULL);
    CHECK(file != INVALID_HANDLE_VALUE);
    LARGE_INTEGER size;
    CHECK(GetFileSizeEx(file, &size));
    CloseHandle(file);
    CHECK(DeleteFileW(path));
    return size.QuadPart;
}

static BOOL AnyListFile(void)
{
    WCHAR pattern[MAX_PATH + 64];
    lstrcpyW(pattern, t_root);
    lstrcatW(pattern, LIST_PREFIX L"*");
    WIN32_FIND_DATAW found;
    HANDLE search = FindFirstFileW(pattern, &found);
    if (search == INVALID_HANDLE_VALUE)
        return FALSE;
    FindClose(search);
    return TRUE;
}

static void InvokeSelection(IExplorerCommand *command, DWORD count, int pathLength)
{
    FakeArray *selection = NewSelection(count, pathLength);
    LONGLONG utf8 = 0;
    for (DWORD i = 0; i < count; i++)
        utf8 += WideCharToMultiByte(CP_UTF8, 0, selection->items[i].path, pathLength, NULL, 0, NULL, NULL) + 2;
    int before = t_started;
    CHECK(IExplorerCommand_Invoke(command, &selection->iface, NULL) == S_OK);
    CHECK(t_started == before + 1);
    LONGLONG inlineLength = 1 + lstrlenW(t_module) - lstrlenW(L"FileeExplorerMenu.dll") + lstrlenW(APP_EXE)
                            + lstrlenW(L"\" --convert") + (LONGLONG)count * (pathLength + 3);
    LONGLONG list = TakeListFile();
    CHECK(list == (inlineLength < MAX_COMMAND_LINE ? -1 : utf8));
    if (list < 0)
        CHECK(lstrlenW(t_commandLine) == inlineLength);
    CHECK(!AnyListFile());
    FreeSelection(selection);
}

static void TestInvoke(IExplorerCommand *command)
{
    InvokeSelection(command, 1, 1);
    InvokeSelection(command, 3, 260);
    InvokeSelection(command, 1, 32760);
    InvokeSelection(command, 20000, 120);
    // Từng chữ một quanh ngưỡng đổi sang tệp danh sách, và quanh các mốc nở của vùng đệm chữ (1024, 2048...).
    for (int length = 31900; length < 32010; length++)
        InvokeSelection(command, 1, length);
    for (int length = 940; length < 1030; length++)
        InvokeSelection(command, 1, length);

    FakeArray *selection = NewSelection(3, 30);
    free(selection->items[1].path);
    selection->items[1].path = NULL; // mục ảo bị bỏ qua
    CHECK(IExplorerCommand_Invoke(command, &selection->iface, NULL) == S_OK);
    selection->countFails = TRUE;
    CHECK(IExplorerCommand_Invoke(command, &selection->iface, NULL) == E_FAIL);
    FreeSelection(selection);

    selection = NewSelection(0, 0);
    CHECK(IExplorerCommand_Invoke(command, &selection->iface, NULL) == S_FALSE);
    FreeSelection(selection);
    CHECK(IExplorerCommand_Invoke(command, NULL, NULL) == E_INVALIDARG);

    // Không mở được app: báo lỗi và không để lại tệp danh sách.
    selection = NewSelection(400, 200);
    t_processOk = FALSE;
    CHECK(IExplorerCommand_Invoke(command, &selection->iface, NULL) == HRESULT_FROM_WIN32(ERROR_FILE_NOT_FOUND));
    CHECK(!AnyListFile());
    t_processOk = TRUE;

    // Hết bộ nhớ ở từng lần cấp phát: luôn trả lỗi, không rò rỉ, không để lại tệp.
    LONG live = t_live;
    int failed = 0;
    for (int step = 0;; step++)
    {
        t_failAfter = step;
        HRESULT hr = IExplorerCommand_Invoke(command, &selection->iface, NULL);
        t_failAfter = -1;
        CHECK(t_live == live);
        if (SUCCEEDED(hr))
        {
            CHECK(TakeListFile() > 0);
            break;
        }
        CHECK(!AnyListFile());
        failed++;
    }
    CHECK(failed >= 5);
    FreeSelection(selection);
}

static IExplorerCommand *TestFactory(void)
{
    IClassFactory *factory = NULL;
    IExplorerCommand *command = NULL;
    void *other = (void *)1;
    CHECK(DllCanUnloadNow() == S_OK);
    CHECK(DllGetClassObject(&kIidUnknown, &kIidClassFactory, &other) == CLASS_E_CLASSNOTAVAILABLE && !other);
    CHECK(DllGetClassObject(&kClsidCommand, &kIidExplorerCommand, &other) == E_NOINTERFACE && !other);
    CHECK(DllGetClassObject(&kClsidCommand, &kIidClassFactory, (void **)&factory) == S_OK);
    CHECK(DllCanUnloadNow() == S_FALSE);
    CHECK(IClassFactory_LockServer(factory, TRUE) == S_OK && IClassFactory_LockServer(factory, FALSE) == S_OK);
    CHECK(IClassFactory_CreateInstance(factory, (IUnknown *)factory, &kIidExplorerCommand, &other) == CLASS_E_NOAGGREGATION);
    CHECK(IClassFactory_CreateInstance(factory, NULL, &kIidClassFactory, &other) == E_NOINTERFACE && !other);
    CHECK(t_live == 0); // đối tượng tạo dở đã trả
    t_failAfter = 0;
    CHECK(IClassFactory_CreateInstance(factory, NULL, &kIidExplorerCommand, &other) == E_OUTOFMEMORY && !other);
    t_failAfter = -1;
    CHECK(IClassFactory_CreateInstance(factory, NULL, &kIidExplorerCommand, (void **)&command) == S_OK);
    CHECK(IClassFactory_Release(factory) == 1); // đối tượng lệnh còn giữ DLL

    GUID name;
    EXPCMDFLAGS flags = 0x55;
    LPWSTR tip = (LPWSTR)1;
    IEnumExplorerCommand *commands = (IEnumExplorerCommand *)1;
    CHECK(IExplorerCommand_GetCanonicalName(command, &name) == S_OK && SameGuid(&name, &kClsidCommand));
    CHECK(IExplorerCommand_GetFlags(command, &flags) == S_OK && (int)flags == (int)ECF_DEFAULT);
    CHECK(IExplorerCommand_GetToolTip(command, NULL, &tip) == E_NOTIMPL && !tip);
    CHECK(IExplorerCommand_EnumSubCommands(command, &commands) == E_NOTIMPL && !commands);
    CHECK(IExplorerCommand_QueryInterface(command, &kIidUnknown, &other) == S_OK && other == command);
    CHECK(IExplorerCommand_Release(command) == 1);
    return command;
}


// Xoá cả cây thư mục tạm (đường dẫn kết thúc bằng hai ký tự NUL, bỏ dấu '\\' cuối). Bỏ qua lỗi: chỉ gọi khi lượt thử đã hỏng.
static void CleanupTemp(void)
{
    WCHAR path[MAX_PATH + 2];
    size_t length = wcslen(t_root);
    if (length == 0 || length >= MAX_PATH) return;
    memcpy(path, t_root, (length + 1) * sizeof(WCHAR));
    if (path[length - 1] == L'\\') path[--length] = 0;
    path[length + 1] = 0;
    SHFILEOPSTRUCTW operation = {0};
    operation.wFunc = FO_DELETE;
    operation.pFrom = path;
    operation.fFlags = FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT;
    SHFileOperationW(&operation);
}

int wmain(int argc, WCHAR **argv)
{
    // Tự kiểm: tràn một byte có chủ ý phải bị AddressSanitizer chặn (không chặn = bản dịch không có ASan).
    if (argc > 1 && lstrcmpW(argv[1], L"--tran-co-chu-y") == 0)
    {
        volatile SIZE_T size = 16;
        volatile BYTE *block = (volatile BYTE *)HeapAlloc(GetProcessHeap(), 0, size);
        CHECK(block);
        block[size] = 1;
        return 0;
    }

    CHECK(SUCCEEDED(CoInitializeEx(NULL, COINIT_APARTMENTTHREADED)));
    WCHAR temp[MAX_PATH];
    CHECK(GetTempPathW(ARRAYSIZE(temp), temp));
    CHECK(_snwprintf_s(t_root, ARRAYSIZE(t_root) - 1, _TRUNCATE, L"%stsufiles-menu-asan-%lu", temp, GetCurrentProcessId()) > 0);
    CHECK(CreateDirectoryW(t_root, NULL));
    lstrcatW(t_root, L"\\");
    CHECK(_snwprintf_s(t_data, ARRAYSIZE(t_data), _TRUNCATE, L"%sdata", t_root) > 0);
    CHECK(_snwprintf_s(t_titleFile, ARRAYSIZE(t_titleFile), _TRUNCATE, L"%s\\%s", t_data, TITLE_FILE) > 0);
    WCHAR folder[MAX_PATH * 2];
    lstrcpyW(folder, t_titleFile);
    PathRemoveFileSpecW(folder);
    CHECK(SHCreateDirectoryExW(NULL, folder, NULL) == ERROR_SUCCESS);
    t_dataFolder = t_data;
    t_module = L"C:\\Apps\\TsuFiles\\FileeExplorerMenu.dll";
    t_itemVtbl.AddRef = FakeItem_AddRef;
    t_itemVtbl.Release = FakeItem_Release;
    t_itemVtbl.GetDisplayName = FakeItem_GetDisplayName;
    t_arrayVtbl.GetAttributes = FakeArray_GetAttributes;
    t_arrayVtbl.GetCount = FakeArray_GetCount;
    t_arrayVtbl.GetItemAt = FakeArray_GetItemAt;

    IExplorerCommand *command = TestFactory();
    TestTitles(command);
    TestState(command);
    TestModulePaths(command);
    TestInvoke(command);
    CHECK(IExplorerCommand_Release(command) == 0);
    CHECK(DllCanUnloadNow() == S_OK && t_live == 0);

    free(t_commandLine);
    RemoveDirectoryW(folder); // ...\data\TsuMIND\TsuFiles
    PathRemoveFileSpecW(folder);
    RemoveDirectoryW(folder);
    RemoveDirectoryW(t_data);
    t_root[lstrlenW(t_root) - 1] = 0;
    CHECK(RemoveDirectoryW(t_root)); // trống = không ca nào để lại tệp
    CoUninitialize();
    puts("Menu Explorer: moi ca dat");
    return 0;
}
