using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace SharpPluginLoader.Core.Memory
{
    /// <summary>
    /// Provides low-level memory reading and writing methods.
    /// </summary>
    public static unsafe class MemoryUtil
    {
        #region Memory Reading/Writing

        /// <summary>
        /// Reads a value of type <typeparamref name="T"/> from a given address.
        /// </summary>
        /// <typeparam name="T">The type of the value</typeparam>
        /// <param name="address">The address to read from</param>
        /// <returns>The value read</returns>
        public static T Read<T>(nint address) where T : unmanaged
        {
            return *(T*)address;
        }

        /// <summary>
        /// Reads a pointer of type <typeparamref name="T"/>* from a given address.
        /// </summary>
        /// <typeparam name="T">The type of the pointer</typeparam>
        /// <param name="address">The address to read from</param>
        /// <returns>The pointer read</returns>
        public static T* ReadPointer<T>(nint address) where T : unmanaged
        {
            return *(T**)address;
        }

        /// <summary>
        /// Gets a reference to a value of type <typeparamref name="T"/> from a given address.
        /// </summary>
        /// <typeparam name="T">The type of the value</typeparam>
        /// <param name="address">The address to read from</param>
        /// <returns>A reference to the value read</returns>
        public static ref T GetRef<T>(nint address) where T : unmanaged
        {
            return ref *(T*)address;
        }

        /// <summary>
        /// Reads an array of type <typeparamref name="T"/>[] from a given address.
        /// </summary>
        /// <typeparam name="T">The type of the array</typeparam>
        /// <param name="address">The address to read from</param>
        /// <param name="count">The number of elements to read</param>
        /// <returns>The array read</returns>
        /// <remarks>This method copies the data into managed memory.</remarks>
        public static T[] ReadArray<T>(nint address, int count = 1) where T : unmanaged
        {
            var array = new T[count];
            for (var i = 0; i < count; i++)
                array[i] = Read<T>(address + i * sizeof(T));

            return array;
        }

        /// <summary>
        /// Reads a struct of type <typeparamref name="T"/> from a given address.
        /// </summary>
        /// <typeparam name="T">The type of the struct</typeparam>
        /// <param name="address">The address to read from</param>
        /// <returns>The struct read</returns>
        /// <remarks>This method copies the data into managed memory.</remarks>
        public static T ReadStruct<T>(nint address) where T : struct
        {
            return Marshal.PtrToStructure<T>(address);
        }

        /// <summary>
        /// Reads an array of structs of type <typeparamref name="T"/>[] from a given address.
        /// </summary>
        /// <typeparam name="T">The type of the struct</typeparam>
        /// <param name="address">The address to read from</param>
        /// <param name="count">The number of elements to read</param>
        /// <returns>The array read</returns>
        /// <remarks>This method copies the data into managed memory.</remarks>
        public static T[] ReadStructArray<T>(nint address, int count = 1) where T : struct
        {
            var array = new T[count];
            for (var i = 0; i < count; i++)
                array[i] = ReadStruct<T>(address + i * Marshal.SizeOf<T>());

            return array;
        }

        /// <summary>
        /// Reads a specified number of bytes from a given address.
        /// </summary>
        /// <param name="address">The address to read from</param>
        /// <param name="count">The number of bytes to read</param>
        /// <returns>The bytes read</returns>
        public static byte[] ReadBytes(nint address, int count)
        {
            var bytes = new byte[count];
            Marshal.Copy(address, bytes, 0, count);
            return bytes;
        }

        /// <summary>
        /// Writes a specified number of bytes to a given address.
        /// </summary>
        /// <remarks>Do not write to EXE regions using this method. Use <see cref="WriteBytesSafe(nint,byte[])"/> instead.</remarks>
        /// <param name="address">The address to write to</param>
        /// <param name="bytes">The bytes to write</param>
        public static void WriteBytes(nint address, byte[] bytes)
        {
            Marshal.Copy(bytes, 0, address, bytes.Length);
        }

        /// <summary>
        /// Writes a specified number of bytes to a given address.
        /// </summary>
        /// <remarks>This method changes the memory protection of the page prior to writing, and is thus safe to use on EXE regions.</remarks>
        /// <param name="address">The address to write to</param>
        /// <param name="bytes">The bytes to write</param>
        public static void WriteBytesSafe(nint address, byte[] bytes)
        {
            using var protection = new MemoryProtection(address, bytes.Length);
            Marshal.Copy(bytes, 0, address, bytes.Length);
        }

        /// <summary>
        /// Executes f while the memory region given is set to R/W/X permissions.
        /// </summary>
        /// <param name="address">The start address of the memory region</param>
        /// <param name="size">The size of the memory region</param>
        /// <param name="f">The function to execute</param>
        public static void WithRwx(nint address, int size, Action<nint> f)
        {
            using var prot = new MemoryProtection(address, size);
            f(address);
        }

        #region Mirror Methods for long

        /// <inheritdoc cref="Read{T}(nint)"/>
        public static T Read<T>(long address) where T : unmanaged
        {
            return *(T*)address;
        }

        /// <inheritdoc cref="ReadPointer{T}(nint)"/>
        public static T* ReadPointer<T>(long address) where T : unmanaged
        {
            return *(T**)address;
        }

        /// <inheritdoc cref="GetRef{T}(nint)"/>
        public static ref T GetRef<T>(long address) where T : unmanaged
        {
            return ref *(T*)address;
        }

        /// <inheritdoc cref="ReadArray{T}(nint,int)"/>
        public static T[] ReadArray<T>(long address, int count = 1) where T : unmanaged
        {
            var array = new T[count];
            for (var i = 0; i < count; i++)
                array[i] = Read<T>(address + i * sizeof(T));

            return array;
        }

        /// <inheritdoc cref="ReadStruct{T}(nint)"/>
        public static T ReadStruct<T>(long address) where T : struct
        {
            return Marshal.PtrToStructure<T>((nint)address);
        }

        /// <inheritdoc cref="ReadStructArray{T}(nint,int)"/>
        public static T[] ReadStructArray<T>(long address, int count = 1) where T : struct
        {
            var array = new T[count];
            for (var i = 0; i < count; i++)
                array[i] = ReadStruct<T>(address + i * Marshal.SizeOf<T>());

            return array;
        }

        /// <inheritdoc cref="WithRwx(nint,int,Action{nint})"/>
        public static void WithRwx(long address, int size, Action<long> f)
        {
            using var prot = new MemoryProtection((nint)address, size);
            f(address);
        }

        /// <inheritdoc cref="ReadBytes(nint,int)"/>
        public static byte[] ReadBytes(long address, int count)
        {
            return ReadBytes((nint)address, count);
        }

        /// <inheritdoc cref="WriteBytes(nint,byte[])"/>
        public static void WriteBytes(long address, byte[] bytes)
        {
            WriteBytes((nint)address, bytes);
        }

        /// <inheritdoc cref="WriteBytesSafe(nint,byte[])"/>
        public static void WriteBytesSafe(long address, byte[] bytes)
        {
            WriteBytesSafe((nint)address, bytes);
        }

        #endregion

        #endregion

        #region Memory Allocation

        /// <summary>
        /// Allocates a block of native memory of the specified size.
        /// </summary>
        /// <param name="size">The size of the block to allocate</param>
        /// <returns>The address of the allocated block</returns>
        /// <remarks>
        /// Any memory allocated using this method must be freed using either <see cref="Free(nint)"/> or <see cref="Free(void*)"/>.
        /// to avoid memory leaks.
        /// </remarks>
        public static nint Alloc(long size)
        {
            return (nint)NativeMemory.Alloc((nuint)size);
        }

        /// <summary>
        /// Reallocates a block of native memory to the specified size.
        /// </summary>
        /// <param name="address">The address of the block to reallocate</param>
        /// <param name="newSize">The new size of the block</param>
        /// <returns>The address of the reallocated block</returns>
        public static nint Realloc(nint address, long newSize)
        {
            return (nint)NativeMemory.Realloc((void*)address, (nuint)newSize);
        }

        /// <summary>
        /// Allocates an array of type <typeparamref name="T"/>[] of the specified size in native memory.
        /// </summary>
        /// <typeparam name="T">The type of the array</typeparam>
        /// <param name="count">The size of the array</param>
        /// <returns>The address of the allocated array</returns>
        /// <remarks>
        /// Generally, if you need to allocate an array of native memory, you should use <see cref="NativeArray{T}.Create"/>.
        /// If you <i>do</i> use this method, you must free the memory using <see cref="Free(nint)"/> or <see cref="Free(void*)"/>.
        /// </remarks>
        public static T* Alloc<T>(long count = 1) where T : unmanaged
        {
            return (T*)NativeMemory.Alloc((nuint)(count * sizeof(T)));
        }

        /// <summary>
        /// Reallocates an array of type <typeparamref name="T"/>[] to the specified size in native memory.
        /// </summary>
        /// <typeparam name="T">The type of the array</typeparam>
        /// <param name="address">The address of the array to reallocate</param>
        /// <param name="count">The new size of the array</param>
        /// <returns>The address of the reallocated array</returns>
        /// <remarks>
        /// Generally, if you need an array in native memory, you should use a <see cref="NativeArray{T}"/>
        /// with <see cref="NativeArray{T}.Resize(int)"/>.
        /// </remarks>
        public static T* Realloc<T>(T* address, long count) where T : unmanaged
        {
            return (T*)NativeMemory.Realloc(address, (nuint)(count * sizeof(T)));
        }

        /// <summary>
        /// Frees a block of native memory.
        /// </summary>
        /// <param name="address">The address of the block to free</param>
        public static void Free(nint address)
        {
            NativeMemory.Free((void*)address);
        }

        /// <summary>
        /// Frees a block of native memory.
        /// </summary>
        /// <param name="address">The address of the block to free</param>
        public static void Free(void* address)
        {
            NativeMemory.Free(address);
        }

        #endregion

        #region Copying

        /// <summary>
        /// Copies a block of memory from one address to another.
        /// </summary>
        /// <param name="source">The source address</param>
        /// <param name="destination">The destination address</param>
        /// <param name="count">The number of bytes to copy</param>
        public static void Copy(nint source, nint destination, long count)
        {
            NativeMemory.Copy((void*)source, (void*)destination, (nuint)count);
        }

        /// <inheritdoc cref="Copy(nint,nint,long)"/>
        public static void Copy(long source, long destination, long count)
        {
            NativeMemory.Copy((void*)source, (void*)destination, (nuint)count);
        }

        /// <inheritdoc cref="Copy(nint,nint,long)"/>
        public static void Copy(void* source, void* destination, long count)
        {
            NativeMemory.Copy(source, destination, (nuint)count);
        }

        /// <summary>
        /// Copies <paramref name="count"/> elements of type <typeparamref name="T"/> from one address to another.
        /// </summary>
        /// <typeparam name="T">The type of the elements</typeparam>
        /// <param name="source">The source address</param>
        /// <param name="destination">The destination address</param>
        /// <param name="count">The number of elements to copy</param>
        public static void Copy<T>(T* source, T* destination, int count) where T : unmanaged
        {
            var size = count * sizeof(T);
            NativeMemory.Copy(source, destination, (nuint)size);
        }

        #endregion

        #region Strings

        /// <summary>
        /// Gets the length of a null-terminated string at a given address.
        /// </summary>
        /// <param name="address">The address of the string</param>
        /// <returns>The length of the string</returns>
        /// <remarks>
        /// This method counts the number of bytes, not the number of characters.
        /// </remarks>
        public static int StringLength(nint address) => StringLength(address, -1);

        /// <inheritdoc cref="StringLength(nint)"/>
        /// <param name="address">The address of the string</param>
        /// <param name="max">The maximum number of bytes to read, -1 for no limit</param>
        public static int StringLength(nint address, int max)
        {
            var ptr = (byte*)address;
            var length = 0;

            while (*ptr != 0 && (max == -1 || length < max))
            {
                ptr++;
                length++;
            }

            return length;
        }

        /// <summary>
        /// Reads a null-terminated string from a given address.
        /// </summary>
        /// <param name="address">The address of the string</param>
        /// <param name="encoding">The encoding to use, or UTF8 if no encoding is given</param>
        /// <returns>The string read</returns>
        public static string ReadString(nint address, Encoding? encoding = null)
        {
            var length = StringLength(address);
            return (encoding ?? Encoding.UTF8).GetString((byte*)address, length);
        }

        /// <summary>
        /// Creates a nullterminated, UTF8-Encoded string from the given string.
        /// </summary>
        /// <param name="str">The string to convert.</param>
        /// <returns>An array of bytes representing the encoded string.</returns>
        public static NativeArray<byte> CreateNullterminated(string str) => CreateNullterminated(str, Encoding.UTF8);

        /// <summary>
        /// Creates a nullterminated string with the given encoding from the given string.
        /// </summary>
        /// <param name="str">The string to encode</param>
        /// <param name="encoding">The encoding to use</param>
        /// <returns>An array of bytes representing the encoded string.</returns>
        public static NativeArray<byte> CreateNullterminated(string str, Encoding encoding)
        {
            var bytes = encoding.GetBytes(str);
            var ptr = Alloc<byte>(bytes.Length + 1);
            ptr[bytes.Length] = 0;

            fixed (byte* src = bytes)
                Copy(src, ptr, bytes.Length);

            return new NativeArray<byte>((nint)ptr, bytes.Length + 1);
        }

        #region Mirror Methods for long

        /// <inheritdoc cref="StringLength(nint)"/>
        public static int StringLength(long address) => StringLength((nint)address);

        /// <inheritdoc cref="StringLength(nint, int)"/>
        public static int StringLength(long address, int max) => StringLength((nint)address, max);

        /// <inheritdoc cref="ReadString(nint,Encoding)"/>
        public static string ReadString(long address, Encoding? encoding = null) => ReadString((nint)address, encoding);

        #endregion

        #region Mirror Methods for byte*

        /// <inheritdoc cref="StringLength(nint)"/>
        public static int StringLength(byte* address) => StringLength((nint)address);

        /// <inheritdoc cref="StringLength(nint, int)"/>
        public static int StringLength(byte* address, int max) => StringLength((nint)address, max);

        /// <inheritdoc cref="ReadString(nint,Encoding)"/>
        public static string ReadString(byte* address, Encoding? encoding = null) => ReadString((nint)address, encoding);

        #endregion

        #endregion

        /// <summary>
        /// Creates a span around a native array from a given address and count.
        /// </summary>
        /// <typeparam name="T">The type of the array</typeparam>
        /// <param name="address">The address of the first element</param>
        /// <param name="count">The length of the array</param>
        /// <returns>A new span that represents the native array</returns>
        public static Span<T> AsSpan<T>(nint address, int count) where T : unmanaged
        {
            return new Span<T>((void*)address, count);
        }

        /// <inheritdoc cref="AsSpan{T}(nint,int)"/>
        public static Span<T> AsSpan<T>(long address, int count) where T : unmanaged
        {
            return new Span<T>((void*)address, count);
        }

        /// <summary>
        /// Converts a given reference to a pointer.
        /// </summary>
        /// <typeparam name="T">The type of the value</typeparam>
        /// <param name="value">The reference to convert</param>
        /// <returns>A pointer of type <typeparamref name="T"/>* that points to <paramref name="value"/></returns>
        public static T* AsPointer<T>(ref T value) where T : unmanaged
        {
            return (T*)Unsafe.AsPointer(ref value);
        }

        /// <summary>
        /// Converts a given pointer to a reference.
        /// </summary>
        /// <typeparam name="T">The type of the value</typeparam>
        /// <param name="address">The pointer to convert</param>
        /// <returns>A reference of type <typeparamref name="T"/> that points to <paramref name="address"/></returns>
        public static ref T AsRef<T>(T* address) where T : unmanaged
        {
            return ref Unsafe.AsRef<T>(address);
        }

        /// <summary>
        /// Gets the address of a given reference.
        /// </summary>
        /// <typeparam name="T">The type of the value</typeparam>
        /// <param name="value">The reference to convert</param>
        /// <returns>An address that points to <paramref name="value"/></returns>
        public static nint AddressOf<T>(ref T value) where T : unmanaged
        {
            return (nint)Unsafe.AsPointer(ref value);
        }
    }
}
