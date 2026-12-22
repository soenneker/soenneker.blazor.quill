using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using Soenneker.Blazor.Extensions.IJSObjectReferences;
using Soenneker.Asyncs.Initializers;
using Soenneker.Asyncs.Locks;
using Soenneker.Blazor.Quill.Abstract;
using Soenneker.Blazor.Quill.Dtos;
using Soenneker.Blazor.Quill.Options;
using Soenneker.Blazor.Quill.Utils;
using Soenneker.Blazor.Utils.ModuleImport.Abstract;
using Soenneker.Blazor.Utils.ResourceLoader.Abstract;
using Soenneker.Extensions.CancellationTokens;
using Soenneker.Utils.CancellationScopes;

namespace Soenneker.Blazor.Quill;

/// <inheritdoc cref="IQuillInterop"/>
public sealed class QuillInterop : IQuillInterop
{
    private static readonly QuillOptions _defaults = new();
    private static readonly object _defaultPayload = JsonSerializer.SerializeToElement(_defaults, InteropJsonContext.Default.QuillOptions);
    private static readonly object _zero = 0;
    private static readonly object _enabled = true;
    private static readonly object _disabled = false;

    private const string _modulePath = "_content/Soenneker.Blazor.Quill/js/quillinterop.min.js";
    private const string _quillVariable = "Quill";

    private readonly JsonSerializerOptions _jsonOptions;
    private readonly IResourceLoader _resourceLoader;
    private readonly IModuleImportUtil _moduleImportUtil;
    private readonly AsyncInitializer<bool> _scriptInitializer;
    private readonly AsyncInitializer _moduleInitializer;
    private readonly HashSet<string> _loadedStyles = [];
    private readonly AsyncLock _styleLock = new();
    private readonly CancellationScope _cancellationScope = new();

    public QuillInterop(IResourceLoader resourceLoader, IModuleImportUtil moduleImportUtil, JsonSerializerContext? jsonContext = null)
    {
        _jsonOptions = InteropJsonContext.WithContext(jsonContext);
        _resourceLoader = resourceLoader;
        _moduleImportUtil = moduleImportUtil;
        _scriptInitializer = new AsyncInitializer<bool>(InitializeScript);
        _moduleInitializer = new AsyncInitializer(InitializeModule);
    }

    private async ValueTask InitializeScript(bool useCdn, CancellationToken cancellationToken)
    {
        string scriptPath = QuillAssetUtil.GetScriptPath(useCdn);
        await _resourceLoader.LoadScriptAndWaitForVariable(scriptPath, _quillVariable, cancellationToken: cancellationToken);
    }

    private async ValueTask InitializeModule(CancellationToken cancellationToken)
    {
        _ = await _moduleImportUtil.GetContentModuleReference(_modulePath, cancellationToken);
    }

    private async ValueTask EnsureStyleLoaded(string? theme, bool useCdn, CancellationToken cancellationToken)
    {
        string? stylePath = QuillAssetUtil.GetStylePath(theme, useCdn);

        if (stylePath == null)
            return;

        using (await _styleLock.Lock(cancellationToken))
        {
            if (_loadedStyles.Contains(stylePath))
                return;

            await _resourceLoader.LoadStyle(stylePath, cancellationToken: cancellationToken);
            _loadedStyles.Add(stylePath);
        }
    }

    public async ValueTask Initialize(CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            QuillOptions options = _defaults;

            await _scriptInitializer.Init(options.UseCdn, linked);
            await _moduleInitializer.Init(linked);
            await EnsureStyleLoaded(options.Theme, options.UseCdn, linked);
        }
    }

    public async ValueTask Create(string elementId, DotNetObjectReference<QuillEventBridge> dotNetReference, QuillOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            options ??= _defaults;

            await _scriptInitializer.Init(options.UseCdn, linked);
            await _moduleInitializer.Init(linked);
            await EnsureStyleLoaded(options.Theme, options.UseCdn, linked);

            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("create", linked, elementId, dotNetReference,
                ReferenceEquals(options, _defaults) ? _defaultPayload :
                    JsonSerializer.SerializeToElement(options, (JsonTypeInfo<QuillOptions>)_jsonOptions.GetTypeInfo(typeof(QuillOptions))));
        }
    }

    public async ValueTask Destroy(string elementId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("destroy", linked, elementId);
        }
    }

    public async ValueTask<string?> GetHtml(string elementId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            return await module.InvokeWithContextAsync<string?>("getHtml", linked, elementId);
        }
    }

    public async ValueTask SetHtml(string elementId, string? html, string source = "api", CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? cancellationSource);

        using (cancellationSource)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("setHtml", linked, elementId, html, source);
        }
    }

    public async ValueTask<string> GetText(string elementId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            return await module.InvokeWithContextAsync<string>("getText", linked, elementId);
        }
    }

    public async ValueTask SetText(string elementId, string? text, string source = "api", CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? cancellationSource);

        using (cancellationSource)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("setText", linked, elementId, text, source);
        }
    }

    public async ValueTask<string> GetContents(string elementId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            return await module.InvokeWithContextAsync<string>("getContents", linked, elementId);
        }
    }

    public async ValueTask SetContents(string elementId, string contentsJson, string source = "api", CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? cancellationSource);

        using (cancellationSource)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("setContents", linked, elementId, contentsJson, source);
        }
    }

    public async ValueTask Enable(string elementId, bool enabled = true, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("enable", linked, elementId, enabled ? _enabled : _disabled);
        }
    }

    public async ValueTask Focus(string elementId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("focus", linked, elementId);
        }
    }

    public async ValueTask Blur(string elementId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("blur", linked, elementId);
        }
    }

    public async ValueTask<QuillSelectionRange?> GetSelection(string elementId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            return await module.InvokeWithContextAsync("getSelection", InteropJsonContext.Default.QuillSelectionRange, linked, elementId);
        }
    }

    public async ValueTask SetSelection(string elementId, int index, int length = 0, string source = "api", CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? cancellationSource);

        using (cancellationSource)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync("setSelection", linked, elementId, index == 0 ? _zero : index, length == 0 ? _zero : length, source);
        }
    }

    /// <summary>
    /// Asynchronously releases resources used by the current instance.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async ValueTask DisposeAsync()
    {
        await _styleLock.DisposeAsync();
        await _moduleImportUtil.DisposeContentModule(_modulePath);
        await _scriptInitializer.DisposeAsync();
        await _moduleInitializer.DisposeAsync();
        await _cancellationScope.DisposeAsync();
    }
}
