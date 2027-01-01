using CDelta.Ir;
using CDelta.Tests;

namespace CDelta.Projection.Tests;

internal static class Fixtures
{
    public static readonly Fixture Zlib = new(
        "zlib",
        "Zlib",
        ["zlib.h"],
        ["compress", "crc32", "zlibVersion", "gzopen", "gzclose", "gzread", "gzwrite", "Z_OK", "Z_MEM_ERROR", "Z_BUF_ERROR", "Z_STREAM_ERROR", "Z_ERRNO"],
        """
        compress ann.status(type: "Z_", success: zero)
        gzclose ann.status(type: "Z_", success: zero)
        compress.dest ann.sequence(count: destLen)
        compress.destLen ann.inout
        compress.source ann.sequence(count: sourceLen)
        zlibVersion ann.text
        crc32.buf ann.sequence(count: len)
        gzopen ann.owned(release: gzclose) ann.optional
        gzopen.0 ann.text
        gzopen.1 ann.text
        gzread.buf ann.sequence(count: len)
        gzwrite.buf ann.sequence(count: len)
        """,
        """
        prefix Z_
        name gzFile_s GzFile
        name gzopen.0 path
        name gzopen.1 mode
        """);

    public static readonly Fixture Sqlite = new(
        "sqlite3",
        "Sqlite",
        ["sqlite3.h"],
        [
            "sqlite3_open", "sqlite3_close", "sqlite3_exec", "sqlite3_errmsg", "sqlite3_prepare_v2", "sqlite3_step", "sqlite3_finalize",
            "sqlite3_column_int", "sqlite3_column_text", "sqlite3_changes", "sqlite3_libversion", "sqlite3_mprintf",
            "SQLITE_OK", "SQLITE_ERROR", "SQLITE_BUSY", "SQLITE_MISUSE", "SQLITE_ROW", "SQLITE_DONE",
        ],
        """
        sqlite3_open ann.status(type: "SQLITE_", success: zero, mask: 255)
        sqlite3_close ann.status(type: "SQLITE_", success: zero, mask: 255)
        sqlite3_exec ann.status(type: "SQLITE_", success: zero, mask: 255)
        sqlite3_prepare_v2 ann.status(type: "SQLITE_", success: zero, mask: 255)
        sqlite3_step ann.status(type: "SQLITE_", success: SQLITE_ROW, success: SQLITE_DONE, mask: 255)
        sqlite3_finalize ann.status(type: "SQLITE_", success: zero, mask: 255)
        sqlite3_open.ppDb ann.out(when: always) ann.owned(release: sqlite3_close)
        sqlite3_open.filename ann.text
        sqlite3_close.0 ann.consumes
        sqlite3_prepare_v2.zSql ann.sequence(count: nByte) ann.text
        sqlite3_prepare_v2.ppStmt ann.out ann.owned(release: sqlite3_finalize)
        sqlite3_errmsg ann.text ann.borrowed(scope: next, param: 0)
        sqlite3_exec.sql ann.text
        sqlite3_exec.callback ann.stop(when: nonzero)
        sqlite3_exec.3 ann.context(callback: callback, index: 0, scope: call)
        sqlite3_column_text ann.text ann.optional
        sqlite3_libversion ann.text
        """,
        """
        prefix sqlite3_ SQLITE_
        name sqlite3 Database
        name sqlite3_stmt Statement
        free sqlite3_libversion
        """);

    public static readonly Fixture Vulkan = new(
        "vulkan",
        "Vulkan",
        ["vulkan/vulkan_core.h"],
        ["vkEnumerateInstanceExtensionProperties", "vkEnumerateInstanceVersion", "vkCreateInstance", "vkDestroyInstance", "vkEnumeratePhysicalDevices", "VkQueueFlagBits", "VkResult"],
        """
        VkResult ann.status(type: VkResult, success: VK_SUCCESS)
        vkEnumerateInstanceExtensionProperties ann.enumerate(count: pPropertyCount, items: pProperties, incomplete: VK_INCOMPLETE)
        vkEnumerateInstanceExtensionProperties.pLayerName ann.text ann.optional
        vkEnumerateInstanceVersion.pApiVersion ann.out
        vkCreateInstance.pInstance ann.out ann.owned(release: vkDestroyInstance)
        vkCreateInstance.pAllocator ann.optional
        vkEnumeratePhysicalDevices ann.enumerate(count: pPhysicalDeviceCount, items: pPhysicalDevices, incomplete: VK_INCOMPLETE)
        VkQueueFlagBits ann.flags(type: VkQueueFlagBits)
        VkInstanceCreateInfo ann.chain(tag: sType, next: pNext) ann.tag(value: VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO)
        """,
        """
        prefix VK_ Vk vk
        name VkInstance_T Instance
        name VkResult ResultCode
        """);

    public static readonly Fixture Forms = new(
        "forms",
        "Forms",
        ["forms.h"],
        [],
        """
        visit_all.visit ann.stop(when: nonzero)
        visit_all.user ann.context(callback: visit, index: 0, scope: call)
        each_value.user ann.context(callback: each, index: 1, scope: call)
        visit_text.user ann.context(callback: cb, index: 1, scope: call)
        scan_later.user ann.context(callback: cb, index: 0, scope: owner)
        config ann.chain(tag: kind, next: next) ann.tag(value: TAG_CONFIG)
        visit_names.cb ann.stop(when: nonzero)
        visit_names.user ann.context(callback: cb, index: 2, scope: call)
        visit_names.cb.0 ann.text(depth: 1) ann.sequence(count: 1)
        each_names.user ann.context(callback: each, index: 2, scope: call)
        names_fn.0 ann.text(depth: 1) ann.sequence(count: 1)
        open_with.allocator ann.optional ann.default(value: null)
        configure.applied ann.out
        buffer ann.owner(value: data, release: release)
        """,
        "# default policy",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Status = new(
        "status",
        "Status",
        ["status.h"],
        [],
        """
        near_status ann.status(type: near_status, success: NEAR_OK, success: NEAR_DONE)
        far_status ann.status(type: far_status, success: FAR_OK)
        masked_status ann.status(type: masked_status, success: MASKED_OK, mask: 255)
        """,
        "# default policy",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Mapped = new(
        "mapped",
        "Mapped",
        ["mapped.h"],
        [],
        """
        vec_fill.items ann.sequence(count: count)
        vec_sum.items ann.sequence(count: count)
        vec_scale.v ann.inout
        vec_origin.result ann.out(when: always)
        vec_visit.user ann.context(callback: cb, index: 1, scope: call)
        vec_pick.user ann.context(callback: cb, index: 0, scope: call)
        vec_swap.w ann.inout
        """,
        """
        prefix vec_
        type vec2 Mine.Vec2
        type word Mine.Word
        """,
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")],
        """
        using System.Runtime.InteropServices;
        namespace Mine
        {
            public struct Vec2 { public float X; public float Y; }
            [StructLayout(LayoutKind.Explicit)]
            public struct Word { [FieldOffset(0)] public uint Bits; [FieldOffset(0)] public float Value; }
        }
        """);

    public static readonly Fixture Tables = new(
        "tables",
        "Tables",
        ["tables.h"],
        [],
        """
        meter_table ann.table(self: self, size: size)
        meter_table.reset.previous ann.out
        meter_table.label.text ann.text
        meter_table.tick ann.optional
        meter_table.internal ann.hidden
        emitter_table ann.table(context: context)
        data_table ann.table(self: self)
        stray_table ann.table(self: self)
        emitter_table.emit.urgent ann.bool
        source_table ann.table(object: object)
        slot_status ann.status(type: slot_status, success: SLOT_OK)
        meter_make.result ann.out
        emitter_run.context ann.context(callback: table, index: 0, scope: call)
        logger_table ann.table(context: ctx)
        logger_table.ctx ann.context(callback: log, index: 0, scope: owner)
        logger_table.flush ann.optional
        """,
        """
        prefix meter_ emitter_ source_ slot_ SLOT_ logger_ holder_
        name meter_table Meter
        name emitter_table Emitter
        name source_table Source
        """,
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Slots = new(
        "slots",
        "Slots",
        ["slots.h"],
        [],
        """
        rich_table ann.table(self: self)
        hook_table ann.table(context: context)
        view_table ann.table(self: self)
        probe_status ann.status(type: probe_status, success: PROBE_OK)
        rich_table.sum.items ann.sequence(count: count)
        walk_table ann.table(self: self)
        walk_table.labels.names ann.text ann.sequence(count: length)
        rich_table.adopt ann.owned(release: gadget_release)
        rich_table.adopt.gadget ann.owned(release: gadget_release)
        rich_table.probe.made ann.out ann.owned(release: gadget_release)
        rich_table.configure.mode ann.enum(type: mode_kind)
        rich_table.configure.flags ann.flags(type: power_flags)
        rich_table.configure.level ann.default(value: 3)
        rich_table.note.text ann.text
        rich_table.note.extra ann.text ann.optional
        walk_table.each.user ann.context(callback: visit, index: 1, scope: call)
        rich_table.attach.context ann.context(callback: hook, index: 0, scope: call)
        rich_table.lookup.key ann.text
        rich_table.lookup.found ann.out
        rich_table.lookup ann.optional
        ragged_table ann.table(self: self)
        """,
        """
        prefix rich_ walk_ hook_ view_ gadget_ probe_ PROBE_ MODE_ POWER_
        name rich_table Rich
        name hook_table Hook
        name view_table View
        name ragged_table Ragged
        name walk_table Walk
        """,
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Orbit = new(
        "orbit",
        "Orbit",
        ["orbit/schedule/schedule.h", "orbit/schedule/module.h"],
        [],
        File.ReadAllText(Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers", "orbit", "orbit.ann")) + """
        orbit_schedule.add_unit.name ann.text
        orbit_schedule.add_unit.kind ann.text
        orbit_schedule.add_unit.group ann.text ann.optional
        orbit_schedule.add_unit.options ann.optional
        orbit_schedule.add_remote.name ann.text
        orbit_schedule.add_remote.protocol ann.text
        orbit_schedule.connect.unit ann.text
        orbit_schedule.connect.port ann.text
        orbit_schedule.connect.provider ann.text
        orbit_schedule.precede.unit ann.text
        orbit_schedule.precede.port ann.text
        orbit_schedule.precede.earlier ann.text
        orbit_schedule.precede.later ann.text
        orbit_schedule.prefer.protocol ann.text
        orbit_schedule.prefer.unit ann.text
        orbit_schedule.find.name ann.text
        orbit_schedule.find.protocol ann.text
        orbit_schedule.find.out_unit ann.out ann.typed
        orbit_schedule.watch.sink_ctx ann.context(callback: sink, index: 0, scope: owner)
        orbit_schedule.audit.ctx ann.context(callback: report, index: 0, scope: call)
        orbit_schedule.each_unit.ctx ann.context(callback: visit, index: 0, scope: call)
        orbit_schedule.capture.out_snapshot ann.out ann.owned(release: discard)
        orbit_schedule.launch.out_ticket ann.out
        orbit_schedule.clock ann.borrowed(scope: static)
        orbit_ticket.poll.out_outcome ann.out
        """,
        """
        prefix orbit_ ORBIT_
        """,
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Stores = new(
        "stores",
        "Stores",
        ["stores.h"],
        [],
        """
        store_status ann.status(type: store_status, success: STORE_OK)
        store_handle ann.owner(value: ref, release: destroy)
        store_create.out_store ann.out
        """,
        "prefix store_ STORE_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Lates = new(
        "lates",
        "Lates",
        ["lates.h"],
        [],
        """
        late_open ann.owned(release: late_close)
        late_open.name ann.text
        late_put.text ann.text
        """,
        "prefix late_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Scopes = new(
        "scopes",
        "Scopes",
        ["scopes.h"],
        [],
        """
        scope_status ann.status(type: scope_status, success: SCOPE_OK)
        scope_view ann.table(self: self)
        scope_view.section.name ann.text
        scope_view.section.out_view ann.out
        scope_open.name ann.text
        scope_open.out_view ann.out
        """,
        "prefix scope_ SCOPE_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Blends = new(
        "blends",
        "Blends",
        ["blends.h"],
        [],
        """
        blend.weight ann.default(value: 0.5)
        blend.bias ann.default(value: 2.25)
        """,
        "# default policy",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Mixes = new(
        "mixes",
        "Mixes",
        ["mixes.h"],
        [],
        """
        mix.weight ann.default(value: 0.5)
        mix_trailing.weight ann.default(value: 0.5)
        mix_counted.weight ann.default(value: 0.5)
        mix_counted.items ann.sequence(count: count)
        mix_view ann.table(self: self)
        mix_view.scale.factor ann.default(value: 2.0)
        """,
        "prefix mix_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Regions = new(
        "regions",
        "Regions",
        ["regions.h"],
        [],
        """
        region_area_or_unit.box ann.optional
        region_keep.box ann.kept(release: region_free, key: id)
        """,
        "prefix region_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Streams = new(
        "streams",
        "Streams",
        ["streams.h"],
        [],
        """
        stream_status ann.status(type: stream_status, success: STREAM_OK)
        stream_each.user ann.context(callback: visit, index: 2, scope: call)
        """,
        "prefix stream_ STREAM_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Texts = new(
        "texts",
        "Texts",
        ["texts.h"],
        [],
        """
        text_each.user ann.context(callback: sink, index: 3, scope: call)
        text_each.sink.0 ann.text
        text_each.sink.1 ann.text ann.optional
        text_bare.user ann.context(callback: sink, index: 2, scope: call)
        """,
        "prefix text_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Typed = new(
        "typed",
        "Typed",
        ["typed.h"],
        [],
        """
        typed_find ann.typed ann.optional
        typed_must ann.typed
        typed_put.value ann.typed
        typed_fill.value ann.typed
        typed_reg.find ann.typed ann.optional
        typed_reg.store.value ann.typed
        """,
        "prefix typed_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Registry = new(
        "registry",
        "Registry",
        ["registry.h"],
        [],
        """
        registry_status ann.status(type: registry_status, success: REGISTRY_OK)
        registry_shape ann.table(self: self)
        registry_source_table ann.table(object: object)
        registry_get ann.typed(table) ann.optional
        registry_get.name ann.text
        registry_must ann.typed(table)
        registry_must.name ann.text
        registry_put.name ann.text
        registry_put.table ann.typed(table)
        registry_load.name ann.text
        registry_load.out ann.out ann.typed(table)
        registry_find.name ann.text
        registry_find.out ann.out ann.typed(table)
        registry_box.find ann.typed(table) ann.optional
        registry_box.find.name ann.text
        registry_mixed.value ann.typed
        registry_mixed.table ann.typed(table)
        """,
        "prefix registry_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Kept = new(
        "kept",
        "Kept",
        ["kept.h"],
        [],
        """
        kept_hub_new ann.owned(release: kept_hub_free)
        kept_hub_on.user ann.context(callback: hook, index: 1, scope: owner)
        kept_hub_open ann.owned(release: kept_hub_free)
        kept_pair ann.owned(release: kept_hub_free)
        kept_hub_open.user ann.context(callback: hook, index: 1, scope: owner)
        kept_loose.user ann.context(callback: hook, index: 1, scope: owner)
        kept_watch_set.user ann.context(callback: watch, index: 1, scope: kept) ann.kept(release: kept_watch_clear, key: slot)
        kept_hub_watch.user ann.context(callback: watch, index: 1, scope: kept) ann.kept(release: kept_hub_unwatch, key: hub)
        kept_defer.user ann.context(callback: watch, index: 1, scope: copied, size: size)
        kept_log.user ann.context(callback: watch, index: 1, scope: replaced)
        kept_hub_log.user ann.context(callback: hook, index: 1, scope: replaced)
        kept_pair.user ann.context(callback: hook, callback: watch, index: 1, scope: owner)
        kept_unnamed.user ann.context(callback: watch, index: 1, scope: kept)
        kept_once.user ann.context(callback: watch, index: 1, scope: once)
        kept_read.dst ann.sequence(count: count) ann.lent(until: done)
        kept_read.user ann.context(callback: done, index: 1, scope: once)
        kept_write.src ann.sequence(count: count) ann.lent(until: done)
        kept_write.user ann.context(callback: done, index: 1, scope: once)
        kept_stash.dst ann.lent(until: done)
        kept_stash.user ann.context(callback: done, index: 1, scope: once)
        """,
        "prefix kept_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Structs = new(
        "structs",
        "Structs",
        ["structs.h"],
        [],
        """
        st_item.name ann.text
        st_list.items ann.sequence(count: count)
        st_list.visible ann.bool
        st_list.secret ann.hidden
        """,
        "prefix st_ ST_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Contexts = new(
        "contexts",
        "Contexts",
        ["contexts.h"],
        [],
        """
        node_desc.name ann.text
        node_desc.user ann.context(callback: update, callback: finish, index: 0, scope: owner)
        node_desc.finish ann.optional
        node_desc.update.ctx ann.inout
        node_run.ctx ann.inout
        node_group.name ann.text
        node_group.user ann.context(callback: boot, callback: handlers.on, index: 0, scope: owner)
        node_group.handlers ann.sequence(count: handler_count)
        node_handler.signal ann.text
        """,
        "prefix node_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Pointers = new(
        "pointers",
        "Pointers",
        ["pointers.h"],
        [],
        """
        pt_find ann.optional
        pt_shelf ann.table(self: self)
        pt_shelf.weigh.vec ann.optional
        pt_weigh.vec ann.optional ann.default(value: null)
        pt_status ann.status(type: pt_status, success: PT_OK)
        pt_list ann.sequence(count: count)
        pt_list.count ann.out
        pt_cells ann.sequence(count: count)
        pt_bytes ann.sequence(count: count)
        pt_bytes.count ann.out
        pt_loose ann.sequence(count: count)
        pt_shelf.items ann.sequence(count: count)
        pt_shelf.items.count ann.out
        pt_shelf.row ann.sequence(count: count)
        pt_shelf.mapped.data ann.out ann.typed
        pt_shelf.note.data ann.typed
        pt_shelf.peek.data ann.typed
        pt_buffer.data ann.out ann.typed
        pt_pair.data ann.out ann.typed
        pt_pair.length ann.out
        pt_sum.signs ann.sequence(count: count)
        pt_reorder.signs ann.sequence(count: count)
        pt_wall ann.table(self: self)
        pt_wall.hang.signs ann.sequence(count: count)
        pt_store ann.table(self: self)
        pt_store.take ann.owned(release: drop)
        pt_store.open.item ann.out ann.owned(release: drop)
        pt_name.text ann.out ann.text
        pt_read.text ann.out ann.text ann.optional
        pt_sign ann.table(self: self)
        pt_sign.label.text ann.out ann.text
        pt_lend.out ann.out ann.borrowed(scope: static)
        pt_keep.out ann.out
        """,
        "prefix pt_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Sized = new(
        "sized",
        "Sized",
        ["sized.h"],
        [],
        """
        sz_head ann.size(field: size)
        sz_frame ann.size(field: size)
        sz_desc ann.chain(tag: kind, next: next) ann.tag(value: 7) ann.size(field: size)
        sz_odd ann.size(field: size)
        sz_hooked ann.size(field: size)
        sz_desc.next ann.hidden
        sz_maybe.head ann.optional
        sz_read.out ann.out
        sz_edit.head ann.inout
        sz_drop.head ann.default(value: null)
        sz_sum.heads ann.sequence(count: count)
        sz_many.heads ann.sequence(count: count)
        sz_table ann.table(self: self)
        sz_table.give.out ann.out
        """,
        "prefix sz_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture Views = new(
        "views",
        "Views",
        ["views.h"],
        [],
        """
        vw_status ann.status(type: vw_status, success: VW_OK)
        vw_list ann.sequence(count: count)
        vw_list.count ann.out
        vw_first ann.sequence(count: count)
        vw_cells ann.sequence(count: count)
        vw_cells.count ann.out
        vw_read_only ann.sequence(count: count)
        vw_read_only.count ann.out
        vw_writable ann.sequence(count: count)
        vw_writable.count ann.out
        vw_fill.items ann.out ann.sequence(count: count)
        vw_fill.count ann.out
        vw_counted.items ann.out ann.sequence(count: count)
        vw_query.items ann.out ann.sequence(count: count)
        vw_query.count ann.out
        vw_take.items ann.sequence(count: count)
        vw_array.items ann.sequence(count: count)
        vw_loose.items ann.out ann.sequence(count: count)
        vw_holder.items ann.sequence(count: count)
        vw_each.user ann.context(callback: each, index: 0, scope: call)
        vw_each.each.items ann.sequence(count: count)
        vw_table ann.table(self: self)
        vw_table.list ann.sequence(count: count)
        vw_table.list.count ann.out
        vw_table.fill.items ann.out ann.sequence(count: count)
        vw_table.fill.count ann.out
        """,
        "prefix vw_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    public static readonly Fixture[] All = [Zlib, Sqlite, Vulkan, Forms, Mapped, Tables, Slots, Orbit, Stores, Scopes, Blends, Regions, Streams, Texts, Typed, Registry, Kept, Structs, Contexts, Pointers, Sized, Views];
}
