function result = pdqInspectPairing(modelPath, mode)
% Read saved design elements without compiling or simulating the model.
if any(strcmp(mode,{'Class','Sequence'})) && isempty(which('systemcomposer.loadModel'))
    error('pdqPairing:systemcomposer','System Composer is required for this pairing. Enter a target manually to record an unverified link.');
end
[~, model] = fileparts(modelPath);
if bdIsLoaded(model)
    actual = get_param(model,'FileName');
    if ~strcmpi(char(java.io.File(actual).getCanonicalPath()),char(java.io.File(modelPath).getCanonicalPath())) || ...
            strcmp(get_param(model,'Dirty'),'on')
        error('pdqPairing:model','Close the other model or save the loaded model before checking the pairing.');
    end
else
    load_system(modelPath);
    cleanup = onCleanup(@() close_system(model,0)); %#ok<NASGU>
end

targets = repmat(struct('Label','','Locator','','Path',''),0,1);
switch mode
    case 'StateMachine'
        if isempty(which('sfroot'))
            error('pdqPairing:stateflow','Stateflow is required for state machine pairings.');
        end
        charts = find(sfroot,'-isa','Stateflow.Chart');
        for chart = reshape(charts,1,[])
            if ~startsWith(chart.Path,[model '/']), continue; end
            chartId = Simulink.ID.getSID(chart.Path);
            addTarget('Chart',chart.Path,chartId);
            states = find(chart,'-isa','Stateflow.State');
            for state = reshape(states,1,[])
                path = [state.Path '/' state.Name];
                addTarget('State',path,sprintf('%s#%d',chartId,state.SSIdNumber));
            end
            transitions = find(chart,'-isa','Stateflow.Transition');
            for transition = reshape(transitions,1,[])
                label = regexprep(transition.LabelString,'\s+',' ');
                path = sprintf('%s / transition %d %s',transition.Path,transition.SSIdNumber,label);
                addTarget('Transition',strtrim(path),sprintf('%s#%d',chartId,transition.SSIdNumber));
            end
        end
    case 'InternalBlock'
        addTarget('Model',model,model);
        blocks = find_system(model,'SearchDepth',5,'LookUnderMasks','none','FollowLinks','off','Type','Block');
        for i = 1:numel(blocks)
            type = get_param(blocks{i},'BlockType');
            if any(strcmp(type,{'SubSystem','ModelReference','Inport','Outport','PMIOPort'}))
                addTarget(type,blocks{i},Simulink.ID.getSID(blocks{i}));
            end
        end
    case 'Class'
        arch = loadArchitecture(model);
        exported = systemcomposer.exportModel(arch.Name);
        if ~isfield(exported,'domain') || ~strcmpi(exported.domain,'Software')
            error('pdqPairing:software','Choose a System Composer software architecture for a class diagram.');
        end
        addTarget('Software architecture',model,model);
        addComponents(arch.Architecture,model,0);
    case 'Sequence'
        arch = loadArchitecture(model);
        interactions = getInteractions(arch);
        for i = 1:numel(interactions)
            interaction = interactions(i);
            name = char(interaction.Name);
            addTarget('Sequence',name,name);
            for j = 1:numel(interaction.Lifelines)
                path = [name '/' char(interaction.Lifelines(j).Name)];
                addTarget('Lifeline',path,path);
            end
        end
    otherwise
        error('pdqPairing:type','Choose a supported diagram pairing.');
end
result = jsonencode(reshape(num2cell(targets),1,[]));

    function addTarget(kind, path, locator)
        if numel(targets) >= 1000
            error('pdqPairing:limit','This model has more than 1,000 matching elements. Select a smaller model.');
        end
        targets(end+1,1) = struct('Label',[kind ' | ' path],'Locator',locator,'Path',path);
    end

    function addComponents(architecture,parent,depth)
        if depth >= 5, return; end
        components = architecture.Components;
        for j = 1:numel(components)
            component = components(j);
            path = [parent '/' char(component.Name)];
            addTarget('Software component',path,path);
            if ~isempty(component.Architecture)
                addComponents(component.Architecture,path,depth+1);
            end
        end
    end
end

function arch = loadArchitecture(model)
arch = systemcomposer.loadModel(model);
end
