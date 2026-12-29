// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
namespace Vela {
// Sottoinsieme in sola lettura di PortableDeviceApi e PortableDeviceTypes.
internal static class Portable {
    [StructLayout(LayoutKind.Sequential)] struct Key {
        public Guid Group; public uint Id;
        public Key(uint id){Group=new Guid("26d4979a-e643-4626-9e2b-736dc0c92fdc");Id=id;}
    }
    [ComImport,Guid("625e2df8-6392-4cf0-9ad1-3cfa5f17775c"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Open([MarshalAs(UnmanagedType.LPWStr)] string id,Values opts);
        void Unused1();void Content(out Content content);void Unused2();void Unused3();void Close();
    }
    [ComImport,Guid("6a96ed84-7c73-4480-9938-bf5af477d426"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Content {void Unused();void Properties(out Properties p);}
    [ComImport,Guid("7f6d695c-03df-4439-a809-59266beee3a6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Properties {void Unused1();void Unused2();void GetValues([MarshalAs(UnmanagedType.LPWStr)] string id,Keys keys,out Values output);}
    [ComImport,Guid("dada2357-e0ad-492e-98db-dd61c53ba353"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Keys {void Unused1();void Unused2();void Add(ref Key k);}
    [ComImport,Guid("6848f6f2-3155-4f86-b6f5-263eeeab3143"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Values {
        void Unused1();void Unused2();void Unused3();void Unused4();void Unused5();
        void GetStringValue(ref Key key,[MarshalAs(UnmanagedType.LPWStr)]out string value);
        void SetUnsignedIntegerValue(ref Key key,uint value);
        void GetUnsignedIntegerValue(ref Key key,out uint value);
    }
    static object Make(string id){return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id)));}
    public static void Read(Phone p){
        Device d=null;Content content=null;Properties props=null;Keys keys=null;Values cfg=null,values=null;
        try{
            d=(Device)Make("728a21c5-3d9e-48d7-9810-864848f0f404");
            cfg=(Values)Make("0c15d503-d017-47ce-9016-7b3f978721cc");
            Key access=new Key{Group=new Guid("204d9f0c-2292-4080-9f42-40664e70f859"),Id=9};
            cfg.SetUnsignedIntegerValue(ref access,0x80000000);
            d.Open(p.Id,cfg);d.Content(out content);content.Properties(out props);
            keys=(Keys)Make("de2d022d-2480-43be-97f0-d1fa2cf98f4f");
            Key model=new Key(8),firmware=new Key(3),power=new Key(4);
            keys.Add(ref model);keys.Add(ref firmware);keys.Add(ref power);
            props.GetValues("DEVICE",keys,out values);
            try{string name;values.GetStringValue(ref model,out name);if(!String.IsNullOrEmpty(name)&&name.Length<70)p.Model=name;}catch{}
            try{string fw;values.GetStringValue(ref firmware,out fw);if(fw!=null&&Regex.IsMatch(fw,@"^\d{1,2}\.\d+(\.\d+)?$"))p.IOS=fw;}catch{}
            try{uint level;values.GetUnsignedIntegerValue(ref power,out level);if(level<=100)p.Battery=level+"%";}catch{}
        }catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);}
        finally{
            try{if(d!=null)d.Close();}catch{}
            foreach(object x in new object[]{values,keys,props,content,cfg,d})try{if(x!=null)Marshal.ReleaseComObject(x);}catch{}
        }
    }
}
}
