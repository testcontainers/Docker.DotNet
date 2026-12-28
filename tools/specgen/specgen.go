package main

import (
	"bufio"
	"encoding"
	"fmt"
	"go/ast"
	"go/parser"
	"go/token"
	"io/fs"
	"os"
	"os/exec"
	"path"
	"path/filepath"
	"reflect"
	"slices"
	"strconv"
	"strings"

	"github.com/moby/moby/api/types/build"
	"github.com/moby/moby/api/types/container"
	"github.com/moby/moby/api/types/events"
	"github.com/moby/moby/api/types/image"
	"github.com/moby/moby/api/types/jsonstream"
	"github.com/moby/moby/api/types/network"
	"github.com/moby/moby/api/types/plugin"
	"github.com/moby/moby/api/types/registry"
	"github.com/moby/moby/api/types/swarm"
	"github.com/moby/moby/api/types/system"
	"github.com/moby/moby/api/types/volume"
	"github.com/moby/moby/client"
)

var reflectedTypes = map[string]*CSModelType{}

// TypeComments maps package.TypeName to the type's documentation comment
var typeComments = map[string]string{}

// FieldComments maps package.TypeName.FieldName to the field's documentation comment
var fieldComments = map[string]string{}

func typeToKey(t reflect.Type) string {
	return t.String()
}

// TODO: This type is no longer public (the JSON bool field was removed).
// Only the interface is available. For now, create an empty type so the
// code compiles, and we'll figure out the proper implementation later:
// https://github.com/moby/moby/blob/master/client/image_load.go
type ImageLoadResult struct{}

var typesToDisambiguate = map[string]*CSModelType{
	typeToKey(reflect.TypeOf(container.Config{})): {
		Name: "ContainerConfig",
		Properties: []CSProperty{
			{
				Name:       "StopTimeout",
				Type:       CSType{"System", "TimeSpan"},
				Attributes: []CSAttribute{{Type: CSType{"System.Text.Json.Serialization", "JsonConverter"}, Arguments: []CSArgument{{Value: "typeof(JsonTimeSpanSecondsConverter)"}}}},
			},
		},
	},
	typeToKey(reflect.TypeOf(container.HostConfig{})): {
		Properties: []CSProperty{
			{
				Name:       "ConsoleSize",
				Type:       CSType{"", "ConsoleSize"},
				Attributes: []CSAttribute{{Type: CSType{"System.Text.Json.Serialization", "JsonConverter"}, Arguments: []CSArgument{{Value: "typeof(JsonConsoleSizeConverter)"}}}},
			},
		},
	},
	typeToKey(reflect.TypeOf(container.CreateResponse{})): {Name: "CreateContainerResponse"},
	typeToKey(reflect.TypeOf(container.RestartPolicy{})): {
		Properties: []CSProperty{{Name: "Name", Type: CSType{"", "RestartPolicyKind"}}},
	},
	typeToKey(reflect.TypeOf(jsonstream.Error{})): {
		Name: "JSONError",
	},
	typeToKey(reflect.TypeOf(jsonstream.Message{})): {
		Name: "JSONMessage",
		Properties: []CSProperty{
			{
				Name: "Time",
				Type: CSType{"System", "DateTime"},
			},
			{
				Name: "Aux",
				Type: CSType{"", "ObjectExtensionData"},
			},
		},
	},
	typeToKey(reflect.TypeOf(jsonstream.Progress{})): {
		Name: "JSONProgress",
	},
	typeToKey(reflect.TypeOf(CreateContainerParameters{})): {
		Properties: []CSProperty{
			{
				Name:       "StopTimeout",
				Type:       CSType{"System", "TimeSpan"},
				Attributes: []CSAttribute{{Type: CSType{"System.Text.Json.Serialization", "JsonConverter"}, Arguments: []CSArgument{{Value: "typeof(JsonTimeSpanSecondsConverter)"}}}},
			},
		},
	},
	typeToKey(reflect.TypeOf(ContainerExecCreateParameters{})): {
		Properties: []CSProperty{
			{
				Name:       "ConsoleSize",
				Type:       CSType{"", "ConsoleSize"},
				Attributes: []CSAttribute{{Type: CSType{"System.Text.Json.Serialization", "JsonConverter"}, Arguments: []CSArgument{{Value: "typeof(JsonConsoleSizeConverter)"}}}},
			},
		},
	},
	typeToKey(reflect.TypeOf(ContainerExecStartParameters{})): {
		Properties: []CSProperty{
			{
				Name:       "ConsoleSize",
				Type:       CSType{"", "ConsoleSize"},
				Attributes: []CSAttribute{{Type: CSType{"System.Text.Json.Serialization", "JsonConverter"}, Arguments: []CSArgument{{Value: "typeof(JsonConsoleSizeConverter)"}}}},
			},
		},
	},
	typeToKey(reflect.TypeOf(volume.AccessMode{})):     {Name: "VolumeAccessMode"},
	typeToKey(reflect.TypeOf(volume.Info{})):           {Name: "VolumeInfo"},
	typeToKey(reflect.TypeOf(volume.Secret{})):         {Name: "VolumeSecret"},
	typeToKey(reflect.TypeOf(volume.Topology{})):       {Name: "VolumeTopology"},
	typeToKey(reflect.TypeOf(registry.AuthResponse{})): {Name: "AuthResponse"},
	typeToKey(reflect.TypeOf(registry.DistributionInspect{})): {
		Name: "DistributionInspectResponse",
	},
	typeToKey(reflect.TypeOf(registry.SearchResult{})): {Name: "ImageSearchResponse"},
	typeToKey(reflect.TypeOf(swarm.RuntimeSpec{})):     {Name: "SwarmRuntimeSpec"},
	typeToKey(reflect.TypeOf(swarm.ConfigSpec{})):      {Name: "SwarmConfigSpec"},
	typeToKey(reflect.TypeOf(swarm.SecretSpec{})):      {Name: "SwarmSecretSpec"},
	typeToKey(reflect.TypeOf(swarm.Driver{})):          {Name: "SwarmDriver"},
	typeToKey(reflect.TypeOf(swarm.InitRequest{})):     {Name: "SwarmInitParameters"},
	typeToKey(reflect.TypeOf(swarm.IPAMConfig{})):      {Name: "SwarmIPAMConfig"},
	typeToKey(reflect.TypeOf(swarm.JoinRequest{})):     {Name: "SwarmJoinParameters"},
	typeToKey(reflect.TypeOf(swarm.Limit{})):           {Name: "SwarmLimit"},
	typeToKey(reflect.TypeOf(swarm.Network{})):         {Name: "SwarmNetwork"},
	typeToKey(reflect.TypeOf(swarm.Node{})):            {Name: "NodeListResponse"},
	typeToKey(reflect.TypeOf(swarm.NodeSpec{})):        {Name: "NodeUpdateParameters"},
	typeToKey(reflect.TypeOf(swarm.Platform{})):        {Name: "SwarmPlatform"},
	typeToKey(reflect.TypeOf(swarm.Resources{})):       {Name: "SwarmResources"},
	typeToKey(reflect.TypeOf(swarm.RestartPolicy{})):   {Name: "SwarmRestartPolicy"},
	typeToKey(reflect.TypeOf(swarm.Service{})):         {Name: "SwarmService"},
	typeToKey(reflect.TypeOf(swarm.Swarm{})):           {Name: "SwarmInspectResponse"},
	typeToKey(reflect.TypeOf(swarm.Task{})): {
		Name: "TaskResponse",
		Properties: []CSProperty{
			{Name: "DesiredState", Type: CSType{"", "TaskState"}},
		},
	},
	typeToKey(reflect.TypeOf(swarm.TaskStatus{})): {
		Properties: []CSProperty{
			{Name: "State", Type: CSType{"", "TaskState"}},
		},
	},
	typeToKey(reflect.TypeOf(swarm.UpdateConfig{})):    {Name: "SwarmUpdateConfig"},
	typeToKey(reflect.TypeOf(swarm.ConfigReference{})): {Name: "SwarmConfigReference"},
	typeToKey(reflect.TypeOf(container.Summary{})): {
		Name: "ContainerListResponse",
		Properties: []CSProperty{
			{Name: "Created", Type: CSType{"System", "DateTime"}},
		},
	},
	typeToKey(reflect.TypeOf(container.FilesystemChange{})): {
		Name: "ContainerFileSystemChangeResponse",
		Properties: []CSProperty{
			{Name: "Kind", Type: CSType{"", "FileSystemChangeKind"}},
		},
	},
	typeToKey(reflect.TypeOf(container.ExecInspectResponse{})): {
		Name: "ContainerExecInspectResponse",
		Properties: []CSProperty{
			{Name: "DetachKeys", Type: CSType{"", "string"}},
		},
	},
	typeToKey(reflect.TypeOf(container.InspectResponse{})): {
		Name: "ContainerInspectResponse",
		Properties: []CSProperty{
			{Name: "Created", Type: CSType{"System", "DateTime"}},
		},
	},
	typeToKey(reflect.TypeOf(container.PathStat{})):    {Name: "ContainerPathStatResponse"},
	typeToKey(reflect.TypeOf(container.TopResponse{})): {Name: "ContainerProcessesResponse"},
	typeToKey(reflect.TypeOf(container.PruneReport{})): {Name: "ContainersPruneResponse"},
	typeToKey(reflect.TypeOf(image.DeleteResponse{})):  {Name: "ImageDeleteResponse"},
	typeToKey(reflect.TypeOf(image.HistoryResponseItem{})): {
		Name: "ImageHistoryResponse",
		Properties: []CSProperty{
			{Name: "Created", Type: CSType{"System", "DateTime"}},
		},
	},
	typeToKey(reflect.TypeOf(image.InspectResponse{})): {
		Name: "ImageInspectResponse",
		Properties: []CSProperty{
			{Name: "Created", Type: CSType{"System", "DateTime"}},
		},
	},
	typeToKey(reflect.TypeOf(ImageLoadResult{})):   {Name: "ImagesLoadResponse"},
	typeToKey(reflect.TypeOf(image.PruneReport{})): {Name: "ImagesPruneResponse"},
	typeToKey(reflect.TypeOf(image.Summary{})): {
		Name: "ImagesListResponse",
		Properties: []CSProperty{
			{Name: "Created", Type: CSType{"System", "DateTime"}},
		},
	},
	typeToKey(reflect.TypeOf(system.Info{})):                     {Name: "SystemInfoResponse"},
	typeToKey(reflect.TypeOf(client.NetworkConnectOptions{})):    {Name: "NetworkConnectParameters"},
	typeToKey(reflect.TypeOf(client.NetworkDisconnectOptions{})): {Name: "NetworkDisconnectParameters"},
	typeToKey(reflect.TypeOf(network.CreateRequest{})):           {Name: "NetworksCreateParameters"},
	typeToKey(reflect.TypeOf(network.CreateResponse{})):          {Name: "NetworksCreateResponse"},
	typeToKey(reflect.TypeOf(network.Inspect{})):                 {Name: "NetworkResponse"},
	typeToKey(reflect.TypeOf(network.PruneReport{})):             {Name: "NetworksPruneResponse"},
	typeToKey(reflect.TypeOf(network.Task{})):                    {Name: "NetworkTask"},
	typeToKey(reflect.TypeOf(plugin.Args{})):                     {Name: "PluginArgs"},
	typeToKey(reflect.TypeOf(plugin.CapabilityID{})):             {Name: "PluginCapabilityID"},
	typeToKey(reflect.TypeOf(plugin.Config{})):                   {Name: "PluginConfig"},
	typeToKey(reflect.TypeOf(plugin.Device{})):                   {Name: "PluginDevice"},
	typeToKey(reflect.TypeOf(plugin.Env{})):                      {Name: "PluginEnv"},
	typeToKey(reflect.TypeOf(plugin.LinuxConfig{})):              {Name: "PluginLinuxConfig"},
	typeToKey(reflect.TypeOf(plugin.Mount{})):                    {Name: "PluginMount"},
	typeToKey(reflect.TypeOf(plugin.NetworkConfig{})):            {Name: "PluginNetworkConfig"},
	typeToKey(reflect.TypeOf(plugin.Privilege{})):                {Name: "PluginPrivilege"},
	typeToKey(reflect.TypeOf(plugin.RootFS{})):                   {Name: "PluginRootFS"},
	typeToKey(reflect.TypeOf(plugin.Settings{})):                 {Name: "PluginSettings"},
	typeToKey(reflect.TypeOf(plugin.User{})):                     {Name: "PluginUser"},
	typeToKey(reflect.TypeOf(plugin.Interface{})): {
		Name: "PluginInterface",
		Properties: []CSProperty{
			{Name: "Types", Type: CSType{"System.Collections.Generic", "IList<string>"}},
		},
	},
	typeToKey(reflect.TypeOf(build.DiskUsage{})):         {Name: "BuildDiskUsage"},
	typeToKey(reflect.TypeOf(container.DiskUsage{})):     {Name: "ContainerDiskUsage"},
	typeToKey(reflect.TypeOf(container.StatsResponse{})): {Name: "ContainerStatsResponse"},
	typeToKey(reflect.TypeOf(image.DiskUsage{})):         {Name: "ImageDiskUsage"},
	typeToKey(reflect.TypeOf(system.DiskUsage{})):        {Name: "SystemDataUsageInfoResponse"},
	typeToKey(reflect.TypeOf(system.VersionResponse{})):  {Name: "VersionResponse"},
	typeToKey(reflect.TypeOf(volume.DiskUsage{})):        {Name: "VolumeDiskUsage"},
	typeToKey(reflect.TypeOf(volume.PruneReport{})):      {Name: "VolumesPruneResponse"},
	typeToKey(reflect.TypeOf(VolumeResponse{})):          {Name: "VolumeResponse"},
}

var dockerTypesToReflect = []reflect.Type{

	// POST /auth
	reflect.TypeOf(registry.AuthConfig{}),
	reflect.TypeOf(registry.AuthResponse{}),

	// POST /build
	reflect.TypeOf(ImageBuildParameters{}),
	reflect.TypeOf(client.ImageBuildResult{}),

	// POST /commit
	reflect.TypeOf(CommitContainerChangesParameters{}),
	reflect.TypeOf(CommitContainerChangesResponse{}),

	// POST /containers/create
	reflect.TypeOf(CreateContainerParameters{}),
	reflect.TypeOf(container.CreateResponse{}),
	reflect.TypeOf(network.Port{}),

	// GET /containers/json
	reflect.TypeOf(ContainersListParameters{}),
	reflect.TypeOf(container.Summary{}),

	// POST /containers/prune
	reflect.TypeOf(ContainersPruneParameters{}),
	reflect.TypeOf(container.PruneReport{}),

	// DELETE /containers/(id)
	reflect.TypeOf(ContainerRemoveParameters{}),

	// GET /containers/(id)/archive
	reflect.TypeOf(ContainerPathStatParameters{}),
	reflect.TypeOf(container.PathStat{}),

	// PUT /containers/(id)/archive
	reflect.TypeOf(CopyToContainerParameters{}),

	// POST /containers/(id)/attach
	reflect.TypeOf(ContainerAttachParameters{}),

	// POST /containers/(id)/attach/ws

	// GET /containers/(id)/changes
	reflect.TypeOf(container.FilesystemChange{}),

	// POST /containers/(id)/exec
	reflect.TypeOf(ContainerExecCreateParameters{}),
	reflect.TypeOf(ContainerExecCreateResponse{}),

	// GET /containers/(id)/json
	reflect.TypeOf(ContainerInspectParameters{}),
	reflect.TypeOf(container.InspectResponse{}),

	// POST /containers/(id)/kill
	reflect.TypeOf(ContainerKillParameters{}),

	// GET /containers/(id)/logs
	reflect.TypeOf(ContainerLogsParameters{}),

	// POST /containers/(id)/pause

	// POST /containers/(id)/rename
	reflect.TypeOf(ContainerRenameParameters{}),

	// POST /containers/(id)/resize
	// POST /exec/(id)/resize
	reflect.TypeOf(ContainerResizeParameters{}),

	// POST /containers/(id)/restart
	reflect.TypeOf(ContainerRestartParameters{}),

	// POST /containers/(id)/start
	reflect.TypeOf(ContainerStartParameters{}),

	// POST /containers/(id)/stop
	reflect.TypeOf(ContainerStopParameters{}),

	// GET /containers/(id)/stats
	reflect.TypeOf(ContainerStatsParameters{}),
	reflect.TypeOf(container.StatsResponse{}),

	// GET /containers/(id)/top
	reflect.TypeOf(ContainerListProcessesParameters{}),
	reflect.TypeOf(container.TopResponse{}),

	// POST /containers/(id)/unpause

	// POST /containers/(id)/update
	reflect.TypeOf(ContainerUpdateParameters{}),
	reflect.TypeOf(ContainerUpdateResponse{}),

	// POST /containers/(id)/wait
	reflect.TypeOf(ContainerWaitParameters{}),
	reflect.TypeOf(ContainerWaitResponse{}),

	// POST /exec/(id)/start
	reflect.TypeOf(ContainerExecStartParameters{}),

	// GET /exec/(id)/json
	reflect.TypeOf(container.ExecInspectResponse{}),

	// GET /events
	reflect.TypeOf(ContainerEventsParameters{}),
	reflect.TypeOf(events.Actor{}),
	reflect.TypeOf(events.Message{}),

	// GET /distribution/{name}/json
	reflect.TypeOf(registry.DistributionInspect{}),

	// POST /images/create
	reflect.TypeOf(ImagesCreateParameters{}),
	reflect.TypeOf(jsonstream.Message{}),

	// GET /images/get
	// TODO: stream

	// GET /images/json
	reflect.TypeOf(ImagesListParameters{}),
	reflect.TypeOf(image.Summary{}),

	// POST /images/load
	// TODO: headers: application/x-tar body.
	reflect.TypeOf(ImageLoadParameters{}),
	reflect.TypeOf(ImageLoadResult{}),

	// POST /images/prune
	reflect.TypeOf(ImagesPruneParameters{}),
	reflect.TypeOf(image.PruneReport{}),

	// GET /images/search
	reflect.TypeOf(ImagesSearchParameters{}),
	reflect.TypeOf(registry.SearchResult{}),

	// DELETE /images/(id)
	reflect.TypeOf(ImageDeleteParameters{}),
	reflect.TypeOf(image.DeleteResponse{}),

	// GET /images/(id)/history
	reflect.TypeOf(image.HistoryResponseItem{}),

	// GET /images/(id)/json
	reflect.TypeOf(image.InspectResponse{}),

	// POST /images/(id)/push
	reflect.TypeOf(ImagePushParameters{}),

	// POST /images/(id)/tag
	reflect.TypeOf(ImageTagParameters{}),

	// GET /info
	reflect.TypeOf(system.Info{}),
	reflect.TypeOf(registry.ServiceConfig{}),

	// GET /system/df
	reflect.TypeOf(SytemDataUsageInfoParameters{}),
	reflect.TypeOf(system.DiskUsage{}),

	// GET /networks
	reflect.TypeOf(NetworksListParameters{}),
	reflect.TypeOf(network.Inspect{}),

	// POST /networks/create
	reflect.TypeOf(network.CreateRequest{}),
	reflect.TypeOf(network.CreateResponse{}),

	// POST /networks/prune
	reflect.TypeOf(NetworksDeleteUnusedParameters{}),
	reflect.TypeOf(network.PruneReport{}),

	// GET /networks/(id)
	// []NetworkResponse reflected above in GET /networks

	// DELETE /networks/(id)

	// POST /networks/(id)/connect
	reflect.TypeOf(client.NetworkConnectOptions{}),

	// POST /networks/(id)/disconnect
	reflect.TypeOf(client.NetworkDisconnectOptions{}),

	// GET /plugins
	// []Plugin
	reflect.TypeOf(PluginListParameters{}),
	reflect.TypeOf(plugin.Plugin{}),

	// GET /plugins/privileges
	// []Privilege
	reflect.TypeOf(PluginGetPrivilegeParameters{}),
	reflect.TypeOf(plugin.Privilege{}),

	// POST /plugins/pull
	// []PluginConfigArgs
	reflect.TypeOf(PluginInstallParameters{}),

	// GET /plugins/{name}/json
	// Plugin

	// DELETE /plugins/{name}
	reflect.TypeOf(PluginRemoveParameters{}),

	// POST /plugins/{name}/enable
	reflect.TypeOf(PluginEnableParameters{}),

	// POST /plugins/{name}/disable
	reflect.TypeOf(PluginDisableParameters{}),

	// POST /plugins/{name}/upgrade
	// []PluginConfigArgs
	reflect.TypeOf(PluginUpgradeParameters{}),

	// POST /plugins/create
	reflect.TypeOf(PluginCreateParameters{}),

	// POST /plugins/{name}/push

	// POST /plugins/{name}/set
	reflect.TypeOf(PluginConfigureParameters{}),

	// GET /version
	reflect.TypeOf(system.VersionResponse{}),

	// GET /volumes
	reflect.TypeOf(VolumesListParameters{}),
	reflect.TypeOf(VolumesListResponse{}),

	// POST /volumes/create
	reflect.TypeOf(VolumesCreateParameters{}),

	// POST /volumes/prune
	reflect.TypeOf(VolumesPruneParameters{}),
	reflect.TypeOf(volume.PruneReport{}),

	// GET /volumes/(id)
	reflect.TypeOf(VolumeResponse{}),

	// DELETE /volumes/(id)

	//
	// Swarm API
	//

	// POST /swarm/init
	reflect.TypeOf(swarm.InitRequest{}),

	// POST /swarm/join
	reflect.TypeOf(swarm.JoinRequest{}),

	// POST /swarm/leave
	reflect.TypeOf(SwarmLeaveParameters{}),

	// GET /swarm
	reflect.TypeOf(swarm.Swarm{}),

	// GET /swarm/unlockkey
	reflect.TypeOf(SwarmUnlockResponse{}),

	// POST /swarm/update
	reflect.TypeOf(SwarmUpdateParameters{}),

	// POST /swarm/unlock
	reflect.TypeOf(SwarmUnlockParameters{}),

	//
	// Secrets API (swarm)
	//

	// GET /secrets
	// GET /secrets/(id)
	reflect.TypeOf(swarm.Secret{}),

	// POST /secrets/create
	reflect.TypeOf(SecretCreateResponse{}),

	//
	// Configs API (swarm)
	//

	// GET /configs
	// GET /configs/(id)
	reflect.TypeOf(SwarmConfig{}),
	reflect.TypeOf(swarm.ConfigReference{}),

	// POST /configs/create
	reflect.TypeOf(SwarmCreateConfigParameters{}),
	reflect.TypeOf(SwarmCreateConfigResponse{}),

	// POST /configs/(id)/update
	reflect.TypeOf(SwarmUpdateConfigParameters{}),
	reflect.TypeOf(swarm.ConfigSpec{}),

	// GET /services
	// GET /services/(id)
	reflect.TypeOf(swarm.Service{}),
	reflect.TypeOf(ServiceListParameters{}),

	// POST /services/create
	reflect.TypeOf(ServiceCreateParameters{}),
	reflect.TypeOf(swarm.ServiceCreateResponse{}),

	// POST /services/(id)/update
	reflect.TypeOf(ServiceUpdateParameters{}),
	reflect.TypeOf(swarm.ServiceUpdateResponse{}),

	// DELETE /services/(id)

	// GET /services/(id)/logs
	reflect.TypeOf(ServiceLogsParameters{}),

	// GET /tasks
	reflect.TypeOf(TasksListParameters{}),
	reflect.TypeOf(swarm.Task{}),

	// GET /nodes
	// GET /nodes/(id)
	reflect.TypeOf(swarm.Node{}),
	reflect.TypeOf(swarm.TLSInfo{}),

	// DELETE /nodes/(id)
	reflect.TypeOf(NodeRemoveParameters{}),

	// POST /nodes/(id)/update
	reflect.TypeOf(swarm.NodeSpec{}),
}

func csType(t reflect.Type, _ bool) CSType {
	def, ok := CSCustomTypeMap[t]
	if !ok {
		def, ok = CSInboxTypesMap[t.Kind()]
	}

	if ok {
		return def
	}

	switch t.Kind() {
	case reflect.Array:
		return CSType{"", fmt.Sprintf("%s[]", csType(t.Elem(), false).Name)}
	case reflect.Slice:
		return CSType{"System.Collections.Generic", fmt.Sprintf("IList<%s>", csType(t.Elem(), false).Name)}
	case reflect.Map:
		if t.Elem() == EmptyStruct {
			return CSType{"System.Collections.Generic", fmt.Sprintf("IDictionary<%s, EmptyStruct>", csType(t.Key(), false).Name)}
		}
		return CSType{"System.Collections.Generic", fmt.Sprintf("IDictionary<%s, %s>", csType(t.Key(), false).Name, csType(t.Elem(), false).Name)}
	case reflect.Ptr:
		return csType(t.Elem(), true)
	case reflect.Struct:
		if m, ok := reflectedTypes[typeToKey(t)]; ok {
			// We have aliased this type. Return it as a reference.
			return CSType{"", m.Name}
		}
		return CSType{"", t.Name()}
	case reflect.Interface:
		return CSType{"", "object"}
	default:
		panic(fmt.Errorf("cannot convert type %s", t))
	}
}

// textMarshalerType is the reflected type of the encoding.TextMarshaler
// interface.
var textMarshalerType = reflect.TypeOf((*encoding.TextMarshaler)(nil)).Elem()

// isJSONNullable reports whether encoding/json can marshal a value of the
// given type as JSON null. This is the case for nil pointers, interfaces,
// slices and maps. Slice and map types that implement encoding.TextMarshaler
// (e.g. net.IP) are excluded, because encoding/json always marshals them as a
// JSON string, even when they are nil.
func isJSONNullable(t reflect.Type) bool {
	switch t.Kind() {
	case reflect.Ptr, reflect.Interface:
		return true
	case reflect.Slice, reflect.Map:
		return !t.Implements(textMarshalerType)
	default:
		return false
	}
}

func ultimateType(t reflect.Type) reflect.Type {
	for {
		switch t.Kind() {
		case reflect.Array, reflect.Chan, reflect.Map, reflect.Ptr, reflect.Slice:
			t = t.Elem()
		default:
			return t
		}
	}
}

// extractGoCommentsRecursive recursively extracts comments from all Go files in a directory and its subdirectories
func extractGoCommentsRecursive(rootDir string, baseImportPath string) error {
	fset := token.NewFileSet()
	type fileInfo struct {
		importPath string
		file       *ast.File
	}
	files := []fileInfo{}

	// Walk the directory tree
	err := filepath.WalkDir(rootDir, func(filePath string, d fs.DirEntry, err error) error {
		if err != nil {
			return nil
		}

		// Skip vendor directories
		if d.IsDir() && strings.Contains(filePath, "vendor") {
			return filepath.SkipDir
		}

		// Skip non-.go files and test files
		if d.IsDir() || !strings.HasSuffix(d.Name(), ".go") || strings.HasSuffix(d.Name(), "_test.go") {
			return nil
		}

		// Parse the Go file
		file, err := parser.ParseFile(fset, filePath, nil, parser.ParseComments)
		if err != nil {
			fmt.Fprintf(os.Stderr, "Warning: failed to parse %s: %v\n", filePath, err)
			return nil // Skip unparseable files
		}

		// Compute the full import path for this file
		fileDir := filepath.Dir(filePath)
		rel, err := filepath.Rel(rootDir, fileDir)
		if err != nil {
			return err
		}
		fullImportPath := baseImportPath
		if rel != "." {
			fullImportPath = baseImportPath + "/" + filepath.ToSlash(rel)
		}

		files = append(files, fileInfo{importPath: fullImportPath, file: file})
		return nil
	})

	if err != nil {
		return err
	}

	for _, fileInfo := range files {
		file := fileInfo.file
		importPath := fileInfo.importPath

		for _, decl := range file.Decls {
			switch d := decl.(type) {
			case *ast.GenDecl:
				if d.Tok == token.TYPE {
					for _, spec := range d.Specs {
						if typeSpec, ok := spec.(*ast.TypeSpec); ok {
							typeName := typeSpec.Name.Name

							if comment := commentText(typeSpec.Doc, d.Doc); comment != "" {
								typeKey := fmt.Sprintf("%s.%s", importPath, typeName)
								typeComments[typeKey] = comment
							}

							if structType, ok := typeSpec.Type.(*ast.StructType); ok && structType.Fields != nil {
								for _, field := range structType.Fields.List {
									for _, fieldName := range field.Names {
										if fieldComment := commentText(field.Doc, field.Comment); fieldComment != "" {
											fieldKey := fmt.Sprintf("%s.%s.%s", importPath, typeName, fieldName.Name)
											fieldComments[fieldKey] = fieldComment
										}
									}
								}
							}
						}
					}
				}
			}
		}
	}

	return nil
}

// commentText returns the first non-empty comment from the provided groups.
func commentText(groups ...*ast.CommentGroup) string {
	for _, group := range groups {
		if group == nil {
			continue
		}

		if comment := strings.TrimSpace(group.Text()); comment != "" {
			return comment
		}
	}

	return ""
}

// getTypeComment retrieves the documentation comment for a type
func getTypeComment(t reflect.Type) string {
	// Look up using the full package path
	typeKey := fmt.Sprintf("%s.%s", t.PkgPath(), t.Name())
	if comment, ok := typeComments[typeKey]; ok {
		return comment
	}
	return ""
}

// getFieldComment retrieves the documentation comment for a struct field
func getFieldComment(t reflect.Type, fieldName string) string {
	// Look up using the full package path
	fieldKey := fmt.Sprintf("%s.%s.%s", t.PkgPath(), t.Name(), fieldName)
	if comment, ok := fieldComments[fieldKey]; ok {
		return comment
	}
	return ""
}

func reflectTypeMembers(t reflect.Type, m *CSModelType) {
	for i := 0; i < t.NumField(); i++ {
		f := t.Field(i)

		switch f.Type.Kind() {
		case reflect.Func, reflect.Uintptr:
			continue
		}

		if f.Type.Kind() == reflect.Struct && f.Type.Name() == "" {
			inlineStructName := t.Name() + f.Name

			inlineModel := &CSModelType{
				Name:                          inlineStructName,
				SourceName:                    fmt.Sprintf("%s.%s", t, f.Name),
				HasJsonSerializableProperties: true,
			}

			reflectTypeMembers(f.Type, inlineModel)

			reflectedTypes[typeToKey(f.Type)] = inlineModel

			csProp := CSProperty{
				Name:    f.Name,
				Type:    CSType{"", inlineStructName},
				Comment: getFieldComment(t, f.Name),
			}

			jsonTag := strings.Split(f.Tag.Get("json"), ",")
			jsonName := f.Name
			if jsonTag[0] != "" {
				jsonName = jsonTag[0]
			}

			csProp.Attributes = append(csProp.Attributes, CSAttribute{
				Type: CSType{"System.Text.Json.Serialization", "JsonPropertyName"},
				Arguments: []CSArgument{
					{Value: jsonName, Type: CSInboxTypesMap[reflect.String]},
				},
			})

			m.Properties = append(m.Properties, csProp)

			m.HasJsonSerializableProperties = true
		} else if f.Anonymous {
			// If the type is anonymous we need to inline its values to this model.
			clen := len(m.Constructors)
			if clen == 0 {
				// We need to add a default constructor and a custom one since its the first time.
				m.Constructors = append(m.Constructors, CSConstructor{}, CSConstructor{})
			}

			ut := ultimateType(f.Type)
			reflectType(ut)
			newType := reflectedTypes[typeToKey(ut)]
			if newType == nil {
				panic(fmt.Sprintf("Failed to reflect ultimate type (%s) for anonymous member (%s) on type (%s)", ut, f.Name, t))
			}

			m.Constructors[1].Parameters = append(m.Constructors[1].Parameters, CSParameter{newType, f.Name})

			// Now we need to add in all of the inherited types parameters
			m.Properties = append(m.Properties, newType.Properties...)

			if newType.HasJsonSerializableProperties {
				m.HasJsonSerializableProperties = true
			}
		} else {
			// If we are referencing a struct that isnt inline or anonymous we need to update it too.
			if ut := ultimateType(f.Type); ut.Kind() == reflect.Struct {
				if _, ok := CSInboxTypesMap[f.Type.Kind()]; !ok {
					if _, ok := CSCustomTypeMap[f.Type]; !ok {
						reflectType(ut)
					}
				}
			}

			var typeCustomizations *CSModelType
			var hasTypeCustomizations bool
			typeCustomizations, hasTypeCustomizations = typesToDisambiguate[typeToKey(t)]

			// If the json tag says to omit we skip generation.
			jsonTag := strings.Split(f.Tag.Get("json"), ",")
			if jsonTag[0] == "-" {
				continue
			}

			// Create our new property.
			csProp := CSProperty{
				Name:    f.Name,
				Type:    csType(f.Type, false),
				Comment: getFieldComment(t, f.Name),
			}

			jsonName := f.Name
			if jsonTag[0] != "" {
				jsonName = jsonTag[0]
			}

			omitEmpty := slices.Contains(jsonTag, "omitempty")
			omitZero := slices.Contains(jsonTag, "omitzero")

			if hasTypeCustomizations {
				for _, p := range typeCustomizations.Properties {
					if f.Name == p.Name {
						// We have a custom property modification. Change the property.
						csProp.Type = p.Type
						break
					}
				}
			}

			restTag, err := RestTagFromString(f.Tag.Get("rest"))
			if _, ok := f.Tag.Lookup("rest"); ok && err != nil {
				panic(fmt.Sprintf("Failed to parse rest tag for member (%s) on type (%s): %s", f.Name, t, err))
			}

			switch restTag.In {
			case header:
				a := CSAttribute{Type: CSType{"System.Text.Json.Serialization", "JsonIgnore"}}
				csProp.IsOpt = omitEmpty || !restTag.Required
				csProp.Attributes = append(csProp.Attributes, a)
			case query:
				if restTag.Name == "" {
					restTag.Name = strings.ToLower(f.Name)
				}

				queryStringParameter := "QueryStringParameter"
				var leadingArgs []CSArgument

				switch f.Type.Kind() {
				case reflect.Bool:
					queryStringParameter = "QueryStringBoolParameter"
				case reflect.Slice, reflect.Array:
					queryStringParameter = "QueryStringListParameter"
				case reflect.Map:
					queryStringParameter = "QueryStringMapParameter"
					leadingArgs = append(leadingArgs, CSArgument{Value: "typeof(" + csProp.Type.Name + ")"})
				}

				a := CSAttribute{Type: CSType{"", queryStringParameter}}
				a.Arguments = append(a.Arguments, leadingArgs...)
				a.Arguments = append(
					a.Arguments,
					CSArgument{
						restTag.Name,
						CSInboxTypesMap[reflect.String]},
					CSArgument{strconv.FormatBool(restTag.Required),
						CSInboxTypesMap[reflect.Bool]})

				csProp.IsOpt = omitEmpty || !restTag.Required
				csProp.Attributes = append(csProp.Attributes, a)
				csProp.DefaultValue = restTag.Default
			default:
				a := CSAttribute{Type: CSType{"System.Text.Json.Serialization", "JsonPropertyName"}}
				a.Arguments = append(a.Arguments, CSArgument{jsonName, CSInboxTypesMap[reflect.String]})
				csProp.IsOpt = omitEmpty || omitZero || isJSONNullable(f.Type)
				csProp.Attributes = append(csProp.Attributes, a)

				m.HasJsonSerializableProperties = true
			}

			if hasTypeCustomizations {
				for _, p := range typeCustomizations.Properties {
					if f.Name == p.Name {
						csProp.Attributes = append(csProp.Attributes, p.Attributes...)
						break
					}
				}
			}

			// Lastly assign the property to our type.
			m.Properties = append(m.Properties, csProp)
		}
	}

	// If we have no properties, we still want to generate a JsonSerializerContext for this type, so we mark it as having json serializable properties to ensure that happens.
	if len(m.Properties) == 0 {
		m.HasJsonSerializableProperties = true
	}
}

func reflectType(t reflect.Type) {
	k := typeToKey(t)
	var activeType *CSModelType
	var alreadyInserted bool
	if activeType, alreadyInserted = reflectedTypes[k]; alreadyInserted {
		if activeType.IsStarted {
			return
		}
	} else if _, ok := CSCustomTypeMap[t]; ok {
		return
	}

	if t.Name() == "" {
		panic("Unable to reflect a type with no name")
	}

	name := t.Name()
	if n, ok := typesToDisambiguate[k]; ok {
		if n.Name != "" {
			name = n.Name
		}
	}

	if activeType == nil {
		activeType = NewModel(name, t.String())
		activeType.Comment = getTypeComment(t)
	}

	activeType.IsStarted = true

	if !alreadyInserted {
		reflectedTypes[k] = activeType
	}

	reflectTypeMembers(t, activeType)
}

func main() {
	argsLen := len(os.Args)
	sourcePath := ""
	if argsLen >= 2 {
		sourcePath = os.Args[1]
		fmt.Println(sourcePath)
		if _, err := os.Stat(sourcePath); err != nil {
			if os.IsNotExist(err) {
				panic(sourcePath + ", is not a valid directory.")
			}
		}
	} else {
		sourcePath, _ = os.Getwd()
	}

	// Extract comments from moby/moby source files
	mobyModules := []string{
		"github.com/moby/moby/api",
		"github.com/moby/moby/client",
	}

	for _, moduleName := range mobyModules {
		modulePath, err := findGoModulePath(moduleName)
		if err != nil {
			fmt.Printf("Warning: Failed to find module %s: %v\n", moduleName, err)
			continue
		}
		if err := extractGoCommentsRecursive(modulePath, moduleName); err != nil {
			fmt.Printf("Warning: Failed to extract comments from %s: %v\n", modulePath, err)
		}
	}

	// Delete any previously generated files.
	if files, err := os.ReadDir(sourcePath); err != nil {
		panic(err)
	} else {
		for _, file := range files {
			if strings.HasSuffix(file.Name(), ".Generated.cs") {
				if err := os.Remove(path.Join(sourcePath, file.Name())); err != nil {
					panic(err)
				}
			}
		}
	}

	// Reflect the specific docker types we are about and their dependencies.
	for _, t := range dockerTypesToReflect {
		reflectType(t)
	}

	jsonSerializableNames := make([]string, 0, len(reflectedTypes))

	for k, v := range reflectedTypes {
		if _, e := os.Stat(path.Join(sourcePath, v.Name+".Generated.cs")); e == nil {
			panic(fmt.Sprintf("File: (%s.Generated.cs) already exists. Failed to write key same name for key: (%s) type: (%s).", v.Name, k, v.SourceName))
		}

		f, err := os.CreateTemp(sourcePath, "ser")
		if err != nil {
			panic(err)
		}

		defer f.Close()

		b := bufio.NewWriter(f)
		v.Write(b)
		err = b.Flush()
		if err != nil {
			os.Remove(f.Name())
			panic(err)
		}

		f.Close()
		os.Rename(f.Name(), path.Join(sourcePath, v.Name+".Generated.cs"))

		if v.HasJsonSerializableProperties {
			jsonSerializableNames = append(jsonSerializableNames, v.Name)
		}
	}

	slices.Sort(jsonSerializableNames)

	jscf, err := os.Create(path.Join(sourcePath, "DockerModelsJsonSerializerContext.Generated.cs"))
	if err != nil {
		panic(err)
	}

	defer jscf.Close()

	jscb := bufio.NewWriter(jscf)

	fmt.Fprintln(jscb, "namespace Docker.DotNet.Models")
	fmt.Fprintln(jscb, "{")
	for _, name := range jsonSerializableNames {
		fmt.Fprintf(jscb, "    [JsonSerializable(typeof(%s))]\n", name)
	}
	fmt.Fprintln(jscb, "    internal sealed partial class DockerModelsJsonSerializerContext : JsonSerializerContext { }")
	fmt.Fprintln(jscb, "}")

	err = jscb.Flush()
	if err != nil {
		os.Remove(jscf.Name())
		panic(err)
	}

	jscf.Close()
}

func findGoModulePath(moduleName string) (string, error) {
	// Ask the Go toolchain for the resolved module directory instead of reconstructing
	// GOPATH/pkg/mod paths, which can drift from the active module cache and version.
	cmd := exec.Command("go", "list", "-m", "-f", "{{.Dir}}", moduleName)
	output, err := cmd.CombinedOutput()
	if err != nil {
		return "", fmt.Errorf("resolve module %s: %w: %s", moduleName, err, strings.TrimSpace(string(output)))
	}

	modulePath := strings.TrimSpace(string(output))
	if modulePath == "" {
		return "", fmt.Errorf("resolve module %s: empty module directory", moduleName)
	}

	return modulePath, nil
}
