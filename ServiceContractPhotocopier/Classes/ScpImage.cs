using System;
using System.Drawing;
using System.Reflection;
using AutoCount.Images;

namespace ServiceContractPhotocopier.Classes
{
    /// <summary>
    /// AutoCount's toolbar icons, looked up by name instead of called directly.
    ///
    /// IAutoCountImage gains methods between AutoCount builds. A direct call compiled against a
    /// newer build fails on an older one with "Method not found" as soon as the method holding the
    /// call is compiled -- before any try/catch inside it runs -- and that takes the whole form down
    /// (a customer's Maintain Service Contract would not open over GetLargeImage_Delete2). An icon
    /// is never worth a form: a name the customer's build lacks falls back to its known replacement
    /// (build 2.2.29 dropped GetSmallImage_Delete; GetSmallImage_DeleteDetail is the small delete
    /// icon there), then to the same name without its trailing number (Delete2 -> Delete), then to
    /// no icon.
    /// </summary>
    internal static class ScpImage
    {
        public static Image Get(IAutoCountImage images, string methodName)
        {
            if (images == null) return null;
            Image found = Call(images, methodName);
            if (found != null) return found;
            if (methodName == "GetSmallImage_Delete")
            {
                found = Call(images, "GetSmallImage_DeleteDetail");
                if (found != null) return found;
            }
            string plain = methodName.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            return plain == methodName ? null : Call(images, plain);
        }

        private static Image Call(IAutoCountImage images, string methodName)
        {
            try
            {
                MethodInfo m = typeof(IAutoCountImage).GetMethod(methodName, Type.EmptyTypes);
                return m == null ? null : m.Invoke(images, null) as Image;
            }
            catch { return null; }
        }
    }
}
