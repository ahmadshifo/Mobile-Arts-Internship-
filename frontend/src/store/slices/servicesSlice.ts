import {
  createAsyncThunk,
  createSlice,
  type PayloadAction,
} from "@reduxjs/toolkit";
import {
  getOperators,
  getServiceById,
  getServices,
  patchServiceStatus,
  postService,
  putService,
  removeService,
} from "@/lib/api/services";
import type { ServiceFormValues } from "@/lib/validation/service";
import { resetFilters } from "@/store/slices/filtersSlice";
import { addToast } from "@/store/slices/uiSlice";
import { createStaffRequest, type StaffThunkConfig } from "./authSlice";
import type { Operator, Service, ServiceListItem, ServiceStatus } from "@/types/service";
import type { RequestState } from "@/types/request";

type ServicesState = {
  items: ServiceListItem[];
  operators: Operator[] | null;
  selectedService: Service | null;
  detailsId: number | null;
  detailsRequestId: string | null;
  hasLoaded: boolean;
  requests: {
    fetchOperators: RequestState;
    fetchServices: RequestState;
    fetchServiceById: RequestState;
    createService: RequestState;
    updateService: RequestState;
    toggleServiceStatus: Partial<Record<number, RequestState>>;
    deleteService: Partial<Record<number, RequestState>>;
  };
};

const initialState: ServicesState = {
  items: [],
  operators: null,
  selectedService: null,
  detailsId: null,
  detailsRequestId: null,
  hasLoaded: false,
  requests: {
    fetchOperators: { loading: false, error: null },
    fetchServices: { loading: false, error: null },
    fetchServiceById: { loading: false, error: null },
    createService: { loading: false, error: null },
    updateService: { loading: false, error: null },
    toggleServiceStatus: {},
    deleteService: {},
  },
};

type ServiceThunkConfig = StaffThunkConfig & {
  state: StaffThunkConfig["state"] & { services: ServicesState };
  rejectValue: string;
};

export const fetchOperators = createAsyncThunk<Operator[], void, ServiceThunkConfig>(
  "services/fetchOperators",
  async (_, context) => {
    const { rejectWithValue, signal } = context;
    try {
      return await getOperators(createStaffRequest(context), signal);
    } catch (error) {
      return rejectWithValue(getRequestError(error, "Unable to load operators."));
    }
  },
  { condition: (_, { getState }) => !getState().services.requests.fetchOperators.loading },
);

export const fetchServices = createAsyncThunk<ServiceListItem[], void, ServiceThunkConfig>(
  "services/fetchServices",
  async (_, context) => {
    const { rejectWithValue, signal } = context;
    try {
      return await getServices(createStaffRequest(context), signal);
    } catch (error) {
      return rejectWithValue(getRequestError(error, "Unable to load services. Please try again."));
    }
  },
  {
    condition: (_, { getState }) => {
      return !getState().services.requests.fetchServices.loading;
    },
  },
);

function getRequestError(error: unknown, fallback: string): string {
  if (error instanceof Error && error.name === "AbortError") throw error;
  if (error instanceof TypeError) {
    return "Cannot reach the .NET API. Check that it is running and try again.";
  }

  return error instanceof Error ? error.message : fallback;
}

export const toggleServiceStatus = createAsyncThunk<
  Service,
  { id: number; status: ServiceStatus },
  ServiceThunkConfig
>(
  "services/toggleServiceStatus",
  async ({ id, status }, context) => {
    const { dispatch, rejectWithValue } = context;
    try {
      const updatedService = await patchServiceStatus(createStaffRequest(context), id, status);

      dispatch(
        addToast({
          type: "success",
          message:
            updatedService.status === "Active"
              ? "Service activated"
              : "Service paused",
        }),
      );

      return updatedService;
    } catch (error) {
      const message = getRequestError(error, "Unable to update status.");

      dispatch(addToast({ type: "error", message }));

      return rejectWithValue(message);
    }
  },
  {
    condition: ({ id }, { getState }) => {
      const requests = getState().services.requests;

      return (
        !requests.toggleServiceStatus[id]?.loading &&
        !requests.deleteService[id]?.loading
      );
    },
  },
);

export const deleteService = createAsyncThunk<
  number,
  number,
  ServiceThunkConfig
>(
  "services/deleteService",
  async (id, context) => {
    const { dispatch, rejectWithValue } = context;
    try {
      await removeService(createStaffRequest(context), id);

      dispatch(
        addToast({
          type: "success",
          message: "Service deleted",
        }),
      );

      return id;
    } catch (error) {
      const message = getRequestError(error, "Unable to delete service.");

      dispatch(addToast({ type: "error", message }));

      return rejectWithValue(message);
    }
  },
  {
    condition: (id, { getState }) => {
      const requests = getState().services.requests;

      return (
        !requests.deleteService[id]?.loading &&
        !requests.toggleServiceStatus[id]?.loading
      );
    },
  },
);

export const createService = createAsyncThunk<
  Service,
  ServiceFormValues,
  ServiceThunkConfig
>(
  "services/createService",
  async (values, context) => {
    const { dispatch, rejectWithValue } = context;
    try {
      const savedService = await postService(createStaffRequest(context), values);

      dispatch(resetFilters());

      dispatch(
        addToast({
          type: "success",
          message: "Service created",
        }),
      );

      return savedService;
    } catch (error) {
      const message = getRequestError(
        error,
        "Unable to create service.",
      );

      dispatch(
        addToast({
          type: "error",
          message,
        }),
      );

      return rejectWithValue(message);
    }
  },
  {
    condition: (_, { getState }) =>
      !getState().services.requests.createService.loading,
  },
);

export const fetchServiceById = createAsyncThunk<
  Service | null,
  number,
  ServiceThunkConfig
>(
  "services/fetchServiceById",
  async (id, context) => {
    const { signal, rejectWithValue } = context;
    try {
      return await getServiceById(createStaffRequest(context), id, signal);
    } catch (error) {
      return rejectWithValue(
        getRequestError(error, "Unable to load service."),
      );
    }
  },
);

export const updateService = createAsyncThunk<
  Service,
  { id: number; values: ServiceFormValues },
  ServiceThunkConfig
>(
  "services/updateService",
  async ({ id, values }, context) => {
    const { dispatch, rejectWithValue } = context;
    try {
      const savedService = await putService(createStaffRequest(context), id, values);

      dispatch(
        addToast({
          type: "success",
          message: "Service updated",
        }),
      );

      return savedService;
    } catch (error) {
      const message = getRequestError(
        error,
        "Unable to update service.",
      );

      dispatch(addToast({ type: "error", message }));

      return rejectWithValue(message);
    }
  },
  {
    condition: ({ id }, { getState }) => {
      const requests = getState().services.requests;

      return (
        !requests.updateService.loading &&
        !requests.deleteService[id]?.loading &&
        !requests.toggleServiceStatus[id]?.loading
      );
    },
  },
);

const servicesSlice = createSlice({
  name: "services",
  initialState,
  reducers: {  
    clearDeleteError(state, action: PayloadAction<number>) {
        const request = state.requests.deleteService[action.payload];

    if (request) {
                request.error = null;
            }
        },
    },
  extraReducers: (builder) => {
    builder
      .addCase(fetchOperators.pending, (state) => {
        state.requests.fetchOperators = { loading: true, error: null };
      })
      .addCase(fetchOperators.fulfilled, (state, action) => {
        state.operators = action.payload;
        state.requests.fetchOperators = { loading: false, error: null };
      })
      .addCase(fetchOperators.rejected, (state, action) => {
        state.requests.fetchOperators = {
          loading: false,
          error: action.payload ?? "Unable to load operators.",
        };
      })
      .addCase(fetchServiceById.pending, (state, action) => {
        state.selectedService = null;
        state.detailsId = action.meta.arg;
        state.detailsRequestId = action.meta.requestId;

        state.requests.fetchServiceById = {
        loading: true,
        error: null,
        };
      })
      .addCase(fetchServiceById.fulfilled, (state, action) => {
        if (state.detailsRequestId !== action.meta.requestId) {
        return;
        }

        state.selectedService = action.payload;

        state.requests.fetchServiceById = {
        loading: false,
        error: null,
        };
      })
      .addCase(fetchServiceById.rejected, (state, action) => {
        if (state.detailsRequestId !== action.meta.requestId) {
        return;
        }

        state.requests.fetchServiceById = {
        loading: false,
        error: action.meta.aborted
            ? null
            : action.payload ?? "Unable to load service.",
        };
      })
      .addCase(updateService.pending, (state) => {
        state.requests.updateService = {
        loading: true,
        error: null,
        };
      })
      .addCase(updateService.fulfilled, (state, action) => {
        const savedService = action.payload;

        const index = state.items.findIndex(
        (service) => service.id === savedService.id,
        );

        if (index !== -1) {
        state.items[index] = savedService;
        }

        if (state.detailsId === savedService.id) {
        state.selectedService = savedService;
        }

        state.requests.updateService = {
        loading: false,
        error: null,
        };
      })
      .addCase(updateService.rejected, (state, action) => {
        state.requests.updateService = {
        loading: false,
        error: action.payload ?? "Unable to update service.",
        };
      });
    builder
      .addCase(createService.pending, (state) => {
        state.requests.createService = {
        loading: true,
        error: null,
        };
      })
      .addCase(createService.fulfilled, (state, action) => {
        state.items.push(action.payload);

        state.requests.createService = {
        loading: false,
        error: null,
        };
      })
      .addCase(createService.rejected, (state, action) => {
        state.requests.createService = {
        loading: false,
        error: action.payload ?? "Unable to create service.",
        };
      });

    builder
      .addCase(fetchServices.pending, (state) => {
        state.requests.fetchServices.loading = true;
        state.requests.fetchServices.error = null;
      })
      .addCase(fetchServices.fulfilled, (state, action) => {
        state.items = action.payload;
        state.hasLoaded = true;
        state.requests.fetchServices.loading = false;
        state.requests.fetchServices.error = null;
      })
      .addCase(fetchServices.rejected, (state, action) => {
        state.requests.fetchServices.loading = false;
        state.requests.fetchServices.error =
          action.payload ?? "Unable to load services. Please try again.";
      });
      builder
  .addCase(toggleServiceStatus.pending, (state, action) => {
    state.requests.toggleServiceStatus[action.meta.arg.id] = {
      loading: true,
      error: null,
    };
  })
  .addCase(toggleServiceStatus.fulfilled, (state, action) => {
    const updatedService = action.payload;

    const index = state.items.findIndex(
      (service) => service.id === updatedService.id,
    );

    if (index !== -1) {
      state.items[index] = updatedService;
    }

    if (state.selectedService?.id === updatedService.id) {
      state.selectedService = updatedService;
    }

    state.requests.toggleServiceStatus[action.meta.arg.id] = {
      loading: false,
      error: null,
    };
  })
  .addCase(toggleServiceStatus.rejected, (state, action) => {
    state.requests.toggleServiceStatus[action.meta.arg.id] = {
      loading: false,
      error: action.payload ?? "Unable to update status.",
    };
  })
  .addCase(deleteService.pending, (state, action) => {
    state.requests.deleteService[action.meta.arg] = {
      loading: true,
      error: null,
    };
  })
  .addCase(deleteService.fulfilled, (state, action) => {
    const deletedId = action.payload;

    state.items = state.items.filter(
      (service) => service.id !== deletedId,
    );

    if (state.selectedService?.id === deletedId) {
      state.selectedService = null;
    }

    state.requests.deleteService[deletedId] = {
      loading: false,
      error: null,
    };

    delete state.requests.toggleServiceStatus[deletedId];
  })
  .addCase(deleteService.rejected, (state, action) => {
    state.requests.deleteService[action.meta.arg] = {
      loading: false,
      error: action.payload ?? "Unable to delete service.",
    };
  });
  },
});
export const { clearDeleteError } = servicesSlice.actions;
export default servicesSlice.reducer;
