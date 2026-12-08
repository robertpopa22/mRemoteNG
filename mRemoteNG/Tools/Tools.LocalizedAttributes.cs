using System;
using System.ComponentModel;
using System.Globalization;
using mRemoteNG.Resources.Language;

// ReSharper disable ArrangeAccessorOwnerBody

namespace mRemoteNG.Tools
{
    public static class LocalizedAttributes
    {
        [AttributeUsage(AttributeTargets.All, AllowMultiple = false, Inherited = true)]
        public class LocalizedCategoryAttribute(string value, int Order = 1) : CategoryAttribute(value)
        {
            private const int MaxOrder = 10;
            private int Order = Order > MaxOrder ? MaxOrder : Order;

            protected override string GetLocalizedString(string value)
            {
                string OrderPrefix = "";
                for (int x = 0; x <= MaxOrder - Order; x++)
                {
                    OrderPrefix += Convert.ToString("\t", CultureInfo.InvariantCulture);
                }

                CultureInfo culture = Language.Culture ?? CultureInfo.CurrentUICulture;
                return OrderPrefix + (Language.ResourceManager.GetString(value, culture) ?? value);
            }
        }

        [AttributeUsage(AttributeTargets.All, AllowMultiple = false, Inherited = true)]
        public class LocalizedDisplayNameAttribute(string value) : DisplayNameAttribute(value)
        {
            private readonly string _resourceKey = value;

            public override string DisplayName
            {
                get
                {
                    CultureInfo culture = Language.Culture ?? CultureInfo.CurrentUICulture;
                    return Language.ResourceManager.GetString(_resourceKey, culture) ?? _resourceKey;
                }
            }
        }

        [AttributeUsage(AttributeTargets.All, AllowMultiple = false, Inherited = true)]
        public class LocalizedDescriptionAttribute(string value) : DescriptionAttribute(value)
        {
            private readonly string _resourceKey = value;

            public override string Description
            {
                get
                {
                    CultureInfo culture = Language.Culture ?? CultureInfo.CurrentUICulture;
                    return Language.ResourceManager.GetString(_resourceKey, culture) ?? _resourceKey;
                }
            }
        }

        [AttributeUsage(AttributeTargets.All, AllowMultiple = false, Inherited = true)]
        public class LocalizedDefaultValueAttribute(string name) : DefaultValueAttribute(Language.ResourceManager.GetString(name, Language.Culture ?? CultureInfo.CurrentUICulture))
        {

            // This allows localized attributes in a derived class to override a matching
            // non-localized attribute inherited from its base class
            public override object TypeId => typeof(DefaultValueAttribute);
        }

        #region Special localization - with String.Format

        [AttributeUsage(AttributeTargets.All, AllowMultiple = false, Inherited = true)]
        public class LocalizedDisplayNameInheritAttribute(string value) : DisplayNameAttribute(value)
        {
            private readonly string _resourceKey = value;

            public override string DisplayName
            {
                get
                {
                    CultureInfo culture = Language.Culture ?? CultureInfo.CurrentUICulture;
                    string format = Language.ResourceManager.GetString(nameof(Language.FormatInherit), culture) ?? "Inherit {0}";
                    string inner = Language.ResourceManager.GetString(_resourceKey, culture) ?? _resourceKey;
                    return string.Format(culture, format, inner);
                }
            }
        }

        [AttributeUsage(AttributeTargets.All, AllowMultiple = false, Inherited = true)]
        public class LocalizedDescriptionInheritAttribute(string value) : DescriptionAttribute(value)
        {
            private readonly string _resourceKey = value;

            public override string Description
            {
                get
                {
                    CultureInfo culture = Language.Culture ?? CultureInfo.CurrentUICulture;
                    string format = Language.ResourceManager.GetString(nameof(Language.FormatInheritDescription), culture) ?? "Toggle whether this property is inherited from parent folders ({0})";
                    string inner = Language.ResourceManager.GetString(_resourceKey, culture) ?? _resourceKey;
                    return string.Format(culture, format, inner);
                }
            }
        }

        #endregion
    }
}