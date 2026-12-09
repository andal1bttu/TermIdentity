#if WINDOWS
using System;
using System.Runtime.InteropServices;

namespace TermIdentity.App.Platform;

/// <summary>
/// Minimal native UI Automation client (UIAutomationCore COM), so the app does not need the WPF runtime.
/// Only the vtable slots we call are typed; the rest are placeholders that keep the order.
/// </summary>
static class Uia
{
    public const int TreeScope_Children = 2, TreeScope_Descendants = 4;
    public const int RuntimeIdProperty = 30000, ControlTypeProperty = 30003, NameProperty = 30005, SelectionItemIsSelectedProperty = 30079;
    public const int TabControlType = 50018, TabItemControlType = 50019;
    public const int SelectionItemPattern = 10010;

    static readonly Guid CLSID_CUIAutomation8 = new("e22ad333-b25f-460c-83d0-0581107395c9");

    public static IUIAutomation2 Create()
    {
        var t = Type.GetTypeFromCLSID(CLSID_CUIAutomation8, throwOnError: true)!;
        return (IUIAutomation2)Activator.CreateInstance(t)!;
    }

    public static string Key(IUIAutomationElement e) => string.Join(".", e.GetRuntimeId());
}

[ComImport, Guid("34723aff-0c9d-49d0-9896-7ab52df8cd8a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IUIAutomation2
{
    void _CompareElements(); void _CompareRuntimeIds(); void _GetRootElement();
    IUIAutomationElement ElementFromHandle(IntPtr hwnd);
    void _ElementFromPoint(); void _GetFocusedElement(); void _GetRootElementBuildCache(); void _ElementFromHandleBuildCache();
    void _ElementFromPointBuildCache(); void _GetFocusedElementBuildCache(); void _CreateTreeWalker();
    void _ControlViewWalker(); void _ContentViewWalker(); void _RawViewWalker();
    void _RawViewCondition(); void _ControlViewCondition(); void _ContentViewCondition();
    void _CreateCacheRequest(); void _CreateTrueCondition(); void _CreateFalseCondition();
    IUIAutomationCondition CreatePropertyCondition(int propertyId, [MarshalAs(UnmanagedType.Struct)] object value);
    void _CreatePropertyConditionEx();
    IUIAutomationCondition CreateAndCondition(IUIAutomationCondition a, IUIAutomationCondition b);
    void _CreateAndConditionFromArray(); void _CreateAndConditionFromNativeArray();
    void _CreateOrCondition(); void _CreateOrConditionFromArray(); void _CreateOrConditionFromNativeArray(); void _CreateNotCondition();
    void _AddAutomationEventHandler(); void _RemoveAutomationEventHandler();
    void _AddPropertyChangedEventHandlerNativeArray(); void _AddPropertyChangedEventHandler(); void _RemovePropertyChangedEventHandler();
    void _AddStructureChangedEventHandler(); void _RemoveStructureChangedEventHandler();
    void _AddFocusChangedEventHandler(); void _RemoveFocusChangedEventHandler(); void _RemoveAllEventHandlers();
    void _IntNativeArrayToSafeArray(); void _IntSafeArrayToNativeArray(); void _RectToVariant(); void _VariantToRect();
    void _SafeArrayToRectNativeArray(); void _CreateProxyFactoryEntry(); void _ProxyFactoryMapping();
    void _GetPropertyProgrammaticName(); void _GetPatternProgrammaticName();
    void _PollForPotentialSupportedPatterns(); void _PollForPotentialSupportedProperties(); void _CheckNotSupported();
    void _ReservedNotSupportedValue(); void _ReservedMixedAttributeValue();
    void _ElementFromIAccessible(); void _ElementFromIAccessibleBuildCache();
    // IUIAutomation2
    int AutoSetFocus { get; set; }
    uint ConnectionTimeout { get; set; }
    uint TransactionTimeout { get; set; }
}

[ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IUIAutomationCondition { }

[ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IUIAutomationElement
{
    void _SetFocus();
    [return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] int[] GetRuntimeId();
    IUIAutomationElement? FindFirst(int scope, IUIAutomationCondition condition);
    IUIAutomationElementArray? FindAll(int scope, IUIAutomationCondition condition);
    void _FindFirstBuildCache(); void _FindAllBuildCache(); void _BuildUpdatedCache();
    [return: MarshalAs(UnmanagedType.Struct)] object GetCurrentPropertyValue(int propertyId);
    void _GetCurrentPropertyValueEx(); void _GetCachedPropertyValue(); void _GetCachedPropertyValueEx();
    void _GetCurrentPatternAs(); void _GetCachedPatternAs();
    [return: MarshalAs(UnmanagedType.IUnknown)] object? GetCurrentPattern(int patternId);
}

[ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IUIAutomationElementArray
{
    int Length { get; }
    IUIAutomationElement GetElement(int index);
}

[ComImport, Guid("a8efa66a-0fda-421a-9194-38021f3578ea"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IUIAutomationSelectionItemPattern
{
    void Select();
}
#endif
