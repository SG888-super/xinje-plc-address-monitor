#include <windows.h>
#include <ole2.h>
#include <oleauto.h>
#include <stdio.h>
#include <wchar.h>

typedef long HRESULT;
typedef unsigned long ULONG;
typedef void* LPVOID;
typedef const wchar_t* LPCWSTR;

typedef struct ICorRuntimeHostVtbl {
    HRESULT (__stdcall *QueryInterface)(void*, const void*, void**);
    ULONG (__stdcall *AddRef)(void*);
    ULONG (__stdcall *Release)(void*);
    HRESULT (__stdcall *CreateLogicalThreadState)(void*);
    HRESULT (__stdcall *DeleteLogicalThreadState)(void*);
    HRESULT (__stdcall *SwitchInLogicalThreadState)(void*, DWORD*);
    HRESULT (__stdcall *SwitchOutLogicalThreadState)(void*, void**);
    HRESULT (__stdcall *LocksHeldByLogicalThread)(void*, DWORD*);
    HRESULT (__stdcall *MapFile)(void*, HANDLE, HMODULE*);
    HRESULT (__stdcall *GetConfiguration)(void*, void**);
    HRESULT (__stdcall *Start)(void*);
    HRESULT (__stdcall *Stop)(void*);
    HRESULT (__stdcall *CreateDomain)(void*, LPCWSTR, IUnknown*, IUnknown**);
    HRESULT (__stdcall *GetDefaultDomain)(void*, IUnknown**);
} ICorRuntimeHostVtbl;
typedef struct { ICorRuntimeHostVtbl* lpVtbl; } ICorRuntimeHost;
typedef HRESULT (__stdcall *PFN_CorBindToRuntimeEx)(LPCWSTR, LPCWSTR, DWORD, const void*, const void*, void**);

static const GUID CLSID_CorRuntimeHost = {0xCB2F6723,0xAB3A,0x11D2,{0x9C,0x40,0x00,0xC0,0x4F,0xA3,0x0A,0x3E}};
static const GUID IID_ICorRuntimeHost = {0xCB2F6722,0xAB3A,0x11D2,{0x9C,0x40,0x00,0xC0,0x4F,0xA3,0x0A,0x3E}};
static const GUID MY_IID_IDispatch = {0x00020400,0x0000,0x0000,{0xC0,0x00,0x00,0x00,0x00,0x00,0x00,0x46}};
static const GUID IID__AppDomain = {0x05F696DC,0x2B29,0x3663,{0xAD,0x8B,0xC4,0x38,0x9C,0xF2,0xA7,0x13}};
static const GUID IID_NULL_GUID = {0,0,0,{0,0,0,0,0,0,0,0}};
static HMODULE g_hinst;

typedef struct _AppDomainVtbl {
    HRESULT (__stdcall *QueryInterface)(void*, const void*, void**);
    ULONG (__stdcall *AddRef)(void*);
    ULONG (__stdcall *Release)(void*);
    void* slots[48]; // _AppDomain FuncDesc indices 0..47 (IDispatch methods + properties + loaders + ExecuteAssembly)
    HRESULT (__stdcall *ExecuteAssembly_2)(void*, BSTR, long* pRetVal); // FuncDesc index 48
} _AppDomainVtbl;
typedef struct { _AppDomainVtbl* lpVtbl; } _AppDomainObj;

static void logmsg(const wchar_t* s) {
    wchar_t p[MAX_PATH];
    GetTempPathW(MAX_PATH, p);
    wcscat(p, L"XdpBootstrap.log");
    FILE* f = _wfopen(p, L"a, ccs=UTF-8");
    if (f) { fputws(s, f); fputws(L"\n", f); fclose(f); }
}

static DWORD WINAPI worker(void* unused) {
    CoInitializeEx(NULL, COINIT_APARTMENTTHREADED);
    wchar_t self[MAX_PATH]; wchar_t exe[MAX_PATH];
    GetModuleFileNameW(g_hinst, self, MAX_PATH);
    wcscpy(exe, self);
    wchar_t* slash = wcsrchr(exe, L'\\');
    if (slash) wcscpy(slash + 1, L"XdpMemAgentSave2.exe");
    logmsg(L"worker start v2");
    HMODULE core = LoadLibraryW(L"mscoree.dll");
    if (!core) { logmsg(L"LoadLibrary mscoree failed"); return 0; }
    PFN_CorBindToRuntimeEx bind = (PFN_CorBindToRuntimeEx)GetProcAddress(core, "CorBindToRuntimeEx");
    if (!bind) { logmsg(L"CorBindToRuntimeEx missing"); return 0; }
    ICorRuntimeHost* host = NULL;
    HRESULT hr = bind(L"v2.0.50727", NULL, 0, &CLSID_CorRuntimeHost, &IID_ICorRuntimeHost, (void**)&host);
    if (hr < 0 || !host) { wchar_t em[160]; swprintf(em, L"bind failed hr=0x%08X host=%p", (unsigned)hr, host); logmsg(em); return 0; }
    hr = host->lpVtbl->Start(host);
    wchar_t em[160]; swprintf(em, L"Start hr=0x%08X", (unsigned)hr); logmsg(em);
    hr = host->lpVtbl->CreateLogicalThreadState(host);
    swprintf(em, L"CreateLogicalThreadState hr=0x%08X", (unsigned)hr); logmsg(em);
    IUnknown* domain = NULL;
    hr = host->lpVtbl->GetDefaultDomain(host, &domain);
    if (hr < 0 || !domain) { swprintf(em, L"GetDefaultDomain hr=0x%08X", (unsigned)hr); logmsg(em); return 0; }
    _AppDomainObj* ad = NULL;
    hr = domain->lpVtbl->QueryInterface(domain, &IID__AppDomain, (void**)&ad);
    if (hr < 0 || !ad) { swprintf(em, L"_AppDomain QI hr=0x%08X", (unsigned)hr); logmsg(em); return 0; }
    BSTR bexe = SysAllocString(exe); long retVal = 0;
    hr = ad->lpVtbl->ExecuteAssembly_2(ad, bexe, &retVal);
    swprintf(em, L"ExecuteAssembly_2 hr=0x%08X ret=%ld", (unsigned)hr, retVal); logmsg(em);
    return 0;
}

__declspec(dllexport) void RunWorker(void) {
    HANDLE th = CreateThread(NULL, 0, worker, NULL, 0, NULL);
    if (th) CloseHandle(th);
}

BOOL WINAPI DllMain(HINSTANCE hinst, DWORD reason, LPVOID reserved) {
    if (reason == DLL_PROCESS_ATTACH) {
        g_hinst = hinst;
        DisableThreadLibraryCalls(hinst);
    }
    return TRUE;
}

