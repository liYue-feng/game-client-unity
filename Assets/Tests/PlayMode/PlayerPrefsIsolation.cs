using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;

[assembly: IsolatePlayerPrefs]

[AttributeUsage(AttributeTargets.Assembly)]
public sealed class IsolatePlayerPrefsAttribute : Attribute, ITestAction
{
    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test)
    {
        PlayerPrefsScope.Push();
    }

    public void AfterTest(ITest test)
    {
        PlayerPrefsScope.Pop();
    }
}

public static class PlayerPrefsScope
{
    struct PrefEntry
    {
        public string Name;
        public int IntValue;
        public float FloatValue;
        public string StringValue;
        public byte[] Raw;
        public string Kind;
    }

    static readonly Stack<List<PrefEntry>> Stack = new Stack<List<PrefEntry>>();

    public static void Push()
    {
        var snapshot = Read();
        Stack.Push(snapshot);
        if (snapshot == null)
        {
            return;
        }

        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        DestroySingleton("[TalentManager]");
        DestroySingleton("[AchievementManager]");
        DestroySingleton("[OnboardingHost]");
    }

    public static void Pop()
    {
        if (Stack.Count == 0)
        {
            return;
        }

        var snapshot = Stack.Pop();
        if (snapshot == null)
        {
            return;
        }

        Write(snapshot);
    }

    static void DestroySingleton(string name)
    {
        var singleton = GameObject.Find(name);
        if (singleton != null)
        {
            UnityEngine.Object.DestroyImmediate(singleton);
        }
    }

    static string RegistryPath =>
        @"Software\Unity\UnityEditor\" + Application.companyName + "\\" + Application.productName;

    static List<PrefEntry> Read()
    {
        object key = null;
        try
        {
            try
            {
                PlayerPrefs.Save();
            }
            catch (Exception)
            {
            }

            key = OpenKey(false);
            if (key == null && !RegistryAvailable())
            {
                return null;
            }

            var entries = new List<PrefEntry>();
            if (key == null)
            {
                return entries;
            }

            foreach (var storedName in ValueNames(key))
            {
                if (!TryLogicalKey(storedName, out string logical))
                {
                    entries.Add(RawEntry(storedName, key));
                    continue;
                }

                var kind = ValueKind(key, storedName);
                if (kind == "DWord")
                {
                    entries.Add(new PrefEntry
                    {
                        Name = logical,
                        Kind = "int",
                        IntValue = PlayerPrefs.GetInt(logical, 0)
                    });
                    continue;
                }

                var bytes = Value(key, storedName) as byte[];
                if (bytes != null && TryReadString(bytes, out _))
                {
                    entries.Add(new PrefEntry
                    {
                        Name = logical,
                        Kind = "string",
                        StringValue = PlayerPrefs.GetString(logical, string.Empty)
                    });
                    continue;
                }

                if (bytes != null && bytes.Length == 4)
                {
                    entries.Add(new PrefEntry
                    {
                        Name = logical,
                        Kind = "float",
                        FloatValue = PlayerPrefs.GetFloat(logical, BitConverter.ToSingle(bytes, 0))
                    });
                    continue;
                }

                entries.Add(RawEntry(storedName, key));
            }

            return entries;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            CloseKey(key);
        }
    }

    static PrefEntry RawEntry(string storedName, object key)
    {
        var value = Value(key, storedName);
        return new PrefEntry
        {
            Name = storedName,
            Kind = "raw",
            Raw = value as byte[],
            IntValue = value is int number ? number : 0,
            StringValue = ValueKind(key, storedName)
        };
    }

    static void Write(List<PrefEntry> entries)
    {
        PlayerPrefs.DeleteAll();
        var raw = new List<PrefEntry>();
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.Kind == "int")
            {
                PlayerPrefs.SetInt(entry.Name, entry.IntValue);
            }
            else if (entry.Kind == "float")
            {
                PlayerPrefs.SetFloat(entry.Name, entry.FloatValue);
            }
            else if (entry.Kind == "string")
            {
                PlayerPrefs.SetString(entry.Name, entry.StringValue ?? string.Empty);
            }
            else
            {
                raw.Add(entry);
            }
        }

        PlayerPrefs.Save();
        if (raw.Count == 0)
        {
            return;
        }

        var key = OpenKey(true);
        if (key == null)
        {
            return;
        }

        try
        {
            for (int i = 0; i < raw.Count; i++)
            {
                SetRaw(key, raw[i]);
            }
        }
        finally
        {
            CloseKey(key);
        }
    }

    static bool RegistryAvailable()
    {
        return FindRegistryType() != null;
    }

    static Type FindRegistryType()
    {
        var type = Type.GetType("Microsoft.Win32.Registry, mscorlib")
            ?? Type.GetType("Microsoft.Win32.Registry, Microsoft.Win32.Registry")
            ?? Type.GetType("Microsoft.Win32.Registry");
        if (type != null)
        {
            return type;
        }

        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            type = assemblies[i].GetType("Microsoft.Win32.Registry");
            if (type != null)
            {
                return type;
            }
        }

        return null;
    }

    static object OpenKey(bool writable)
    {
        var registry = FindRegistryType();
        if (registry == null)
        {
            return null;
        }

        var currentUser = registry.GetProperty("CurrentUser", BindingFlags.Public | BindingFlags.Static)
            ?.GetValue(null, null);
        if (currentUser == null)
        {
            return null;
        }

        var flags = BindingFlags.Public | BindingFlags.Instance;
        if (writable)
        {
            var create = currentUser.GetType().GetMethod("CreateSubKey", flags, null, new[] { typeof(string) }, null);
            return create?.Invoke(currentUser, new object[] { RegistryPath });
        }

        var open = currentUser.GetType().GetMethod("OpenSubKey", flags, null, new[] { typeof(string) }, null);
        return open?.Invoke(currentUser, new object[] { RegistryPath });
    }

    static void CloseKey(object key)
    {
        if (key == null)
        {
            return;
        }

        var close = key.GetType().GetMethod("Close", Type.EmptyTypes);
        close?.Invoke(key, null);
    }

    static string[] ValueNames(object key)
    {
        return (string[])key.GetType().GetMethod("GetValueNames").Invoke(key, null);
    }

    static object Value(object key, string name)
    {
        return key.GetType().GetMethod("GetValue", new[] { typeof(string) }).Invoke(key, new object[] { name });
    }

    static string ValueKind(object key, string name)
    {
        return key.GetType().GetMethod("GetValueKind", new[] { typeof(string) })
            .Invoke(key, new object[] { name }).ToString();
    }

    static void SetRaw(object key, PrefEntry entry)
    {
        var kindType = key.GetType().Assembly.GetType("Microsoft.Win32.RegistryValueKind");
        var setValue = key.GetType().GetMethod(
            "SetValue",
            new[] { typeof(string), typeof(object), kindType });
        if (entry.StringValue == "DWord")
        {
            setValue.Invoke(key, new object[] { entry.Name, entry.IntValue, Enum.Parse(kindType, "DWord") });
            return;
        }

        if (entry.Raw != null)
        {
            setValue.Invoke(key, new object[] { entry.Name, entry.Raw, Enum.Parse(kindType, "Binary") });
        }
    }

    static bool TryLogicalKey(string storedName, out string logical)
    {
        logical = null;
        int marker = storedName.LastIndexOf("_h", StringComparison.Ordinal);
        if (marker <= 0 || marker + 2 >= storedName.Length)
        {
            return false;
        }

        logical = storedName.Substring(0, marker);
        if (!uint.TryParse(storedName.Substring(marker + 2), out uint storedHash))
        {
            logical = null;
            return false;
        }

        return unchecked((uint)Hash(logical)) == storedHash;
    }

    static int Hash(string key)
    {
        unchecked
        {
            int hash = 5381;
            for (int i = 0; i < key.Length; i++)
            {
                hash = ((hash << 5) + hash) ^ key[i];
            }

            return hash;
        }
    }

    static bool TryReadString(byte[] bytes, out string text)
    {
        text = null;
        if (bytes.Length < 2 || bytes[bytes.Length - 1] != 0)
        {
            return false;
        }

        for (int i = 0; i < bytes.Length - 1; i++)
        {
            byte value = bytes[i];
            if (value != (byte)'\n' && value != (byte)'\r' && value != (byte)'\t' && (value < 32 || value > 126))
            {
                return false;
            }
        }

        text = Encoding.UTF8.GetString(bytes, 0, bytes.Length - 1);
        return true;
    }
}
