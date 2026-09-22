#nullable enable

using System;
using System.Collections.Generic;
using CAD;
using Documents;

namespace SE_Library
{
    public class SystemModelBuilder
    {
        private SE_SystemModel.ModelTypeEnum _modelType = SE_SystemModel.ModelTypeEnum.Other;
        private WorkBreakdownStructure? _wbs;
        private CAD_ChangeOrder? _activeChangeOrder;
        private CAD_ChangeRequest? _activeChangeRequest;
        private readonly List<CAD_Model> _cadModels = new();

        public SystemModelBuilder WithModelType(SE_SystemModel.ModelTypeEnum modelType)
        {
            _modelType = modelType;
            return this;
        }

        public SystemModelBuilder WithWbs(WorkBreakdownStructure wbs)
        {
            _wbs = wbs ?? throw new ArgumentNullException(nameof(wbs));
            return this;
        }

        public SystemModelBuilder WithActiveChangeOrder(CAD_ChangeOrder changeOrder)
        {
            _activeChangeOrder = changeOrder ?? throw new ArgumentNullException(nameof(changeOrder));
            return this;
        }

        public SystemModelBuilder WithActiveChangeRequest(CAD_ChangeRequest changeRequest)
        {
            _activeChangeRequest = changeRequest ?? throw new ArgumentNullException(nameof(changeRequest));
            return this;
        }

        public SystemModelBuilder WithCADModel(CAD_Model model)
        {
            if (model is null) throw new ArgumentNullException(nameof(model));
            if (!_cadModels.Contains(model))
                _cadModels.Add(model);
            return this;
        }

        public SystemModelBuilder WithCADModels(IEnumerable<CAD_Model> models)
        {
            if (models is null) throw new ArgumentNullException(nameof(models));
            foreach (var model in models)
                WithCADModel(model);
            return this;
        }

        public SE_SystemModel Build()
        {
            var systemModel = new SE_SystemModel
            {
                SystemModelType = _modelType,
                Wbs = _wbs,
                ActiveChangeOrder = _activeChangeOrder,
                ActiveChangeRequest = _activeChangeRequest
            };

            foreach (var model in _cadModels)
                systemModel.AddCADModel(model);

            return systemModel;
        }
    }
}
