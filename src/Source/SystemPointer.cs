using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class SystemPointer {
 // .NET Framework embeds a fixed-size hand. Let Windows select and scale IDC_HAND.
 [DllImport("user32.dll",EntryPoint="LoadCursorW",ExactSpelling=true)]
 static extern IntPtr LoadCursor(IntPtr instance,IntPtr resource);
 internal static readonly Cursor Hand;
 static SystemPointer(){
  IntPtr handle=LoadCursor(IntPtr.Zero,new IntPtr(32649));
  // Windows owns this shared handle. Cursor(IntPtr) only wraps it.
  Hand=handle==IntPtr.Zero?Cursors.Default:new Cursor(handle);
 }
}
