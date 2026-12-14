FeatureScript 1890;
import(path : "onshape/std/common.fs", version : "1890.0");

annotation { "Feature Type Name" : "Mounting plate" }
export const mountingPlate = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Plate length" }
        isLength(definition.plateLength, { (millimeter) : [1, 120, 10000] } as LengthBoundSpec);
        annotation { "Name" : "Plate width" }
        isLength(definition.plateWidth, { (millimeter) : [1, 80, 10000] } as LengthBoundSpec);
        annotation { "Name" : "Thickness" }
        isLength(definition.thickness, { (millimeter) : [0.1, 6, 1000] } as LengthBoundSpec);
        annotation { "Name" : "Hole diameter" }
        isLength(definition.holeDiameter, { (millimeter) : [0.1, 6, 1000] } as LengthBoundSpec);
        annotation { "Name" : "Columns along length" }
        isInteger(definition.columns, { (unitless) : [1, 3, 12] } as IntegerBoundSpec);
        annotation { "Name" : "Rows along width" }
        isInteger(definition.rows, { (unitless) : [1, 2, 12] } as IntegerBoundSpec);
        annotation { "Name" : "Lengthwise edge to first hole center" }
        isLength(definition.edgeX, { (millimeter) : [0.1, 12, 5000] } as LengthBoundSpec);
        annotation { "Name" : "Widthwise edge to first hole center" }
        isLength(definition.edgeY, { (millimeter) : [0.1, 12, 5000] } as LengthBoundSpec);
    }
    {
        const radius = definition.holeDiameter / 2;
        const halfLength = definition.plateLength / 2;
        const halfWidth = definition.plateWidth / 2;
        const insetX = definition.columns == 1 ? halfLength : definition.edgeX;
        const insetY = definition.rows == 1 ? halfWidth : definition.edgeY;
        if (insetX <= radius || insetY <= radius)
            throw regenError("Holes must clear the plate edges.", ["holeDiameter", "edgeX", "edgeY"]);

        const pitchX = definition.columns == 1 ? 0 * millimeter :
            (definition.plateLength - 2 * insetX) / (definition.columns - 1);
        const pitchY = definition.rows == 1 ? 0 * millimeter :
            (definition.plateWidth - 2 * insetY) / (definition.rows - 1);
        if ((definition.columns > 1 && pitchX <= definition.holeDiameter) ||
            (definition.rows > 1 && pitchY <= definition.holeDiameter))
            throw regenError("Reduce the hole count, diameter, or edge offsets so holes do not touch.",
                ["columns", "rows", "holeDiameter", "edgeX", "edgeY"]);

        const normal = vector(0, 0, 1);
        const profileId = id + "profile";
        var profile = newSketchOnPlane(context, profileId, {
                    "sketchPlane" : plane(vector(0, 0, 0) * millimeter, normal, vector(1, 0, 0))
                });
        skRectangle(profile, "plate", {
                    "firstCorner" : vector(-halfLength, -halfWidth),
                    "secondCorner" : vector(halfLength, halfWidth)
                });
        for (var row = 0; row < definition.rows; row += 1)
        {
            for (var column = 0; column < definition.columns; column += 1)
            {
                const x = -halfLength + insetX + column * pitchX;
                const y = -halfWidth + insetY + row * pitchY;
                skCircle(profile, "hole" ~ row ~ "_" ~ column, {
                            "center" : vector(x, y),
                            "radius" : radius
                        });
            }
        }

        skSolve(profile);
        opExtrude(context, id + "plateSolid", {
                    "entities" : qSketchRegion(profileId, true),
                    "direction" : normal,
                    "endBound" : BoundingType.BLIND,
                    "endDepth" : definition.thickness
                });
        opDeleteBodies(context, id + "cleanupProfile", {
                    "entities" : qCreatedBy(profileId, EntityType.BODY)
                });
    });
