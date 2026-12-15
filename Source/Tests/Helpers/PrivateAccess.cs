using System;
using System.Reflection;

namespace Tests.Helpers
{
    /// <summary>
    /// Access to private members in tests. Replaces MSTest PrivateObject and PrivateType,
    /// which are available only for .NET Framework.
    /// </summary>
    internal static class PrivateAccess
    {
        private const BindingFlags STATIC_MEMBERS = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

        private const BindingFlags INSTANCE_MEMBERS = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

        internal static object InvokeStatic(Type type, string methodName, params object[] parameters)
        {
            MethodInfo method = FindMethod(type, methodName, STATIC_MEMBERS, parameters);
            return method.Invoke(null, parameters);
        }

        internal static object Invoke(object instance, string methodName, params object[] parameters)
        {
            MethodInfo method = FindMethod(instance.GetType(), methodName, INSTANCE_MEMBERS, parameters);
            return method.Invoke(instance, parameters);
        }

        internal static object GetField(object instance, string fieldName)
        {
            return FindField(instance.GetType(), fieldName, INSTANCE_MEMBERS).GetValue(instance);
        }

        internal static void SetField(object instance, string fieldName, object value)
        {
            FindField(instance.GetType(), fieldName, INSTANCE_MEMBERS).SetValue(instance, value);
        }

        private static FieldInfo FindField(Type type, string fieldName, BindingFlags flags)
        {
            FieldInfo field = type.GetField(fieldName, flags);
            if (field == null)
                throw new MissingFieldException(type.FullName, fieldName);

            return field;
        }

        internal static void SetStaticField(Type type, string fieldName, object value)
        {
            FieldInfo field = type.GetField(fieldName, STATIC_MEMBERS);
            if (field == null)
                throw new MissingFieldException(type.FullName, fieldName);

            field.SetValue(null, value);
        }

        /// <summary>
        /// Overloads are resolved by the parameter types, so the parameters can't be null.
        /// </summary>
        private static MethodInfo FindMethod(Type type, string methodName, BindingFlags flags, object[] parameters)
        {
            Type[] parameterTypes = Array.ConvertAll(parameters, p => p.GetType());
            MethodInfo method = type.GetMethod(methodName, flags, null, parameterTypes, null);
            if (method == null)
                throw new MissingMethodException(type.FullName, methodName);

            return method;
        }
    }
}
