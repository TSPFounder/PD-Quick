from toolset_registry.registration import Registration
from pdquick_facility import PDQuickFacilityTools

_pdquick_registration = Registration([PDQuickFacilityTools])
_pdquick_registration.register()

from pdquick_document_links import register_menu

register_menu()
