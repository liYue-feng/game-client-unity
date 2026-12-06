using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32;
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
        try
        {
            try
            {
                PlayerPrefs.Save();
            }
            catch (Exception)
            {
            }

            using (var key = Registry.CurrentUser.OpenSubKey(RegistryPath))
            {
                var entries = new List<PrefEntry>();
                if (key == null)
                {
                    return entries;
                }

                foreach (var storedName in key.GetValueNames())
                {
                    if (!TryLogicalKey(storedName, out string logical))
                    {
                        entries.Add(RawEntry(storedName, key));
                        continue;
                    }

                    var kind = key.GetValueKind(storedName);
                    if (kind == RegistryValueKind.DWord)
                    {
                        entries.Add(new PrefEntry
                        {
                            Name = logical,
                            Kind = "int",
                            IntValue = PlayerPrefs.GetInt(logical, 0)
                        });
                        continue;
                    }

                    var bytes = key.GetValue(storedName) as byte[];
                    if (bytes == null)
                    {
                        entries.Add(RawEntry(storedName, key));
                        continue;
                    }

                    if (TryReadString(bytes, out string text))
                    {
                        entries.Add(new PrefEntry
                        {
                            Name = logical,
                            Kind = "string",
                            StringValue = PlayerPrefs.GetString(logical, text)
                        });
                        continue;
                    }

                    if (bytes.Length == 4)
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
        }
        catch (Exception)
        {
            return null;
        }
    }

    static PrefEntry RawEntry(string storedName, RegistryKey key)
    {
        var value = key.GetValue(storedName);
        return new PrefEntry
        {
            Name = storedName,
            Kind = "raw",
            Raw = value as byte[],
            IntValue = value is int number ? number : 0,
            StringValue = key.GetValueKind(storedName).ToString()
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

        using (var key = Registry.CurrentUser.CreateSubKey(RegistryPath))
        {
            if (key == null)
            {
                return;
            }

            for (int i = 0; i < raw.Count; i++)
            {
                var entry = raw[i];
                if (entry.StringValue == "DWord")
                {
                    key.SetValue(entry.Name, entry.IntValue, RegistryValueKind.DWord);
                }
                else if (entry.Raw != null)
                {
                    key.SetValue(entry.Name, entry.Raw, RegistryValueKind.Binary);
                }
                else if (entry.StringValue == "String")
                {
                    key.SetValue(entry.Name, string.Empty, RegistryValueKind.String);
                }
            }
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
