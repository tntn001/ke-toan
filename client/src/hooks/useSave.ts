import { notifications } from '@mantine/notifications';
import { useMutation, useQueryClient, type QueryKey } from '@tanstack/react-query';

/** Mutation có thông báo thành công/lỗi và làm mới các query liên quan. */
export function useSave<TArg = void, TRes = unknown>(fn: (arg: TArg) => Promise<TRes>, opts: {
  invalidate?: QueryKey[]; success?: string | false; onSuccess?: (r: TRes) => void;
} = {}) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: (r) => {
      if (opts.success !== false) notifications.show({ color: 'green', message: opts.success ?? 'Đã lưu' });
      opts.invalidate?.forEach((k) => void qc.invalidateQueries({ queryKey: k }));
      opts.onSuccess?.(r);
    },
    onError: (e: Error) => notifications.show({ color: 'red', message: e.message, autoClose: 8000 }),
  });
}
